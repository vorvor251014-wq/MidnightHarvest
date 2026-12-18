# Monsters, Combat, Downed/Revive, Wipe & Floor-5 Boss (Midnight Harvest — Plan 7) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** เพิ่มมอนหลายชนิดที่มีสกิลเฉพาะตัว + AI (patrol/chase/attack) แบบ server-authoritative ตามระดับชั้น (Lv 2/4/6/8/10), การต่อสู้ระยะประชิดด้วยอาวุธพื้นฐาน (LMB ตีเบา 2–3 ทีตายกับมอนเลเวลต่ำ), HP ผู้เล่น/มอน + HUD ขั้นต่ำ, มอนดรอปชิ้นส่วนที่เก็บเข้ากระเป๋ามีน้ำหนัก, ระบบตายรายคน→กลายเป็นร่าง→เพื่อนแบก/ลากไปทางออกชั้น 1 เพื่อชุบพร้อมของ, ทิ้งร่าง→ฟื้นที่บ้านวันถัดไปมือเปล่า, ไวป์เมื่อทุกคนตายพร้อมกัน (เล่นคนเดียวตาย = ไวป์) ผ่านเส้นทาง GameOver/Lobby ที่มีอยู่, และบอสประจำชั้น 5 (`Royal Warden`) ที่เก็บกวาดแล้วปลุกแท่นราชวงศ์ให้ "ตื่น" (hook เงื่อนไขตอนจบ/ดาบราชวงศ์สำหรับ Plan 8)

**Architecture:** แยก "กติกา/ข้อมูล" เป็น C# ล้วน (`CombatTypes` + `CombatRules` + `MonsterRules` + `MonsterDefinition` (ScriptableObject) + `MonsterDatabase` — ค่าคงที่/สูตร/ข้อความทั้งหมด) → "สถานะบนเน็ตเวิร์ก" ยังอยู่ใน `DungeonManager` (server-authoritative: ขยาย `DungeonPlayerEntry` ด้วย `CarrierClientId`, เพิ่ม `DungeonPlayerStatus.Body`, `NetworkList<DungeonPartEntry> _parts`, `NetworkVariable<bool> _bossDefeated`, เมธอด server `ServerMarkDead` (ตั้ง Body) / `ServerPickupBody` / `ServerDropBody` / `ServerReviveCarriedBody` / `ServerPickupPart` / `ServerMarkBossDefeated`, เขียน `TryFinishRun` ใหม่เป็น "มีคน InDungeon → เล่นต่อ; เหลือแต่ Body ทั้งหมด → ไวป์; มี Extracted ปน Body → ทิ้งร่างเป็น Dead มือเปล่าแล้วจบวัน", และ `Request*` + `[ServerRpc]`) → "มอน" เป็น `MonsterDirector : NetworkBehaviour` (อยู่บน prefab `DungeonManager` คู่กับ `DungeonManager`) + `MonsterAgent : NetworkBehaviour` บน prefab มอน 4 ตัว (`NetworkTransform` authority Server, `NetworkVariable` HP/level/floor/state/state) — spawn จาก `DungeonRunView.GetMonsterSpawnPoints(floor)` (เรียงตาม cell→slot), AI tick ฝั่ง server เท่านั้น, player attack ตรวจระยะ/กรวยจากตำแหน่ง server → "ผู้เล่น" เป็น `PlayerCombat : NetworkBehaviour` บน prefab `NetworkPlayer` (HP, `ServerApplyDamage` → HP 0 เรียก `DungeonManager.ServerMarkDead`, `ServerRevive`, owner-only downed state: ปิด `FirstPersonController` + ตามตัวคนแบกเมื่อถูกลาก + ลดความเร็วเมื่อแบก + LMB ตีเบา; วางร่าง = E (DungeonInteractor เมื่อไม่ได้เล็ง interactable)) + `DungeonBodyView` (BoxCollider สำหรับ raycast ของ `DungeonInteractor` เมื่อเป็นร่าง) → "การแสดงผล/สั่งการ" เป็น `DungeonPartView` + `DungeonRunView` (spawn/ซ่อน part views จาก `_parts`), `DungeonInteractor` (raycast เพิ่ม Part/Body/Revive-at-exit), `CombatHud` (uGUI สร้างด้วยโค้ด: HP ผู้เล่น + บรรทัดสถานะ: downed / กำลังแบก / HP มอนที่เล็ง) → ไวป์ใช้เส้นทางเดิมของ Plan 6.5: `EconomyManager.ServerTriggerWipe()` → `GameOverReason.Wipe` → `GameOverStarted` → `LobbyManager.EnterGameOver(Wipe)` → overlay → กลับ Lobby → host กด Start → `ServerStartRound` รีเซ็ตทั้งเกม

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่ ไม่แก้ asmdef**

**Spec:** `C:\Users\vorvo\AppData\Roaming\CindyGlobal\owners\10b9d9ac004da0020f71\bots\cindy-default\workspace\docs\chromademo-design.md` (GDD — §4 ตารางการต่อสู้ [อาวุธพื้นฐานตีมอนเลเวลต่ำ 2–3 ทีตาย; ลงลึกเจอมอนเลเวลสูงต้องเลือกสู้หรือหนี], §5.2 การตาย/คืนชีพ/ไวป์, §5.3 ไอเทม [มอนแต่ละตัวมีสกิลเฉพาะตัว → คราฟต์ได้สกิลบางส่วน — crafting เป็น Plan 8], §5.3.1 น้ำหนัก/Stamina, §5.5 ดันเจี้ยน [MonsterLevel 2/4/6/8/10, ชั้น 5 ด่านทำมือ + ตอนจบซ่อน], §5.8 ทำคล่าว ๆ ก่อน/แยกข้อมูลเป็น SO) + "จุดต่อยอดกับ Plan 7" ใน `docs/superpowers/plans/2026-12-15-dungeon.md` (Plan 6) และ `docs/superpowers/plans/2026-12-15-lobby-round-reset.md` (Plan 6.5) + `docs/superpowers/plans/2026-12-15-items-mana-weight-stamina.md` (น้ำหนัก/กระเป๋า)

**ขอบเขตแผนนี้ (Plan 7 เท่านั้น):**
1. มอน 4 ชนิดจากข้อมูล `MonsterDefinition` (ScriptableObject): **Mana Slime** (สไลม์มานา — กัดระยะประชิด + ดูดมานา), **Storm Bird** (นกพายุ — ยิง gust ระยะไกล), **Water Crab** (ปูพ่นน้ำ — พ่นน้ำเป็นกรวยระยะกลาง), **Royal Warden** (บอสชั้น 5 — ทุบระยะประชิด + Blood Nova เป็นวงกว้าง) + catalog builder สร้าง asset
2. AI แบบ server-authoritative: `Patrol` (เดินไป–กลับระหว่างจุดเกิดกับจุด patrol ในห้อง) → `Chase` (ไล่ผู้เล่น InDungeon ชั้นเดียวกันในระยะ aggro โดยไม่เกิน leash จากจุดเกิด) → `Attack` (face + windup + ตัดสินผลตามสกิล + cooldown) → `Return` (กลับจุดเกิดเมื่อเป้าหลุด/ตาย/ออก) ; spawn เฉพาะห้อง `Combat` (2 ตัว/ห้อง) และ `Finale` (1 บอส) จาก `DungeonRunView.GetMonsterSpawnPoints(floor)`; level จาก `DungeonRules.MonsterLevelForFloor(floor)` (2/4/6/8/10)
3. การต่อสู้ฝั่งผู้เล่น: HP 100, ตีเบาด้วย LMB (6 ดาเมจ, ระยะ 2.6 ม. + รัศมีตัวมอน, กรวย 70°, cooldown 0.45 วิ; ห้ามตีขณะแบก/ตาย; server ตรวจ), มอนโจมตีผู้เล่นผ่าน `PlayerCombat.ServerApplyDamage` → HP 0 → `DungeonManager.ServerMarkDead` ; มอนเวลา 4 (crab 35 HP = 6 ที / 14 ดาเมจ) ต้องเลือกสู้หรือหนี
4. มอนดรอปชิ้นส่วน (deterministic จาก `RunSeed` + `MonsterId`): `MonsterPartKind` 4 ชนิด (Mana Slime Gel 0.5 kg, Storm Feather 0.25 kg, Water Crab Shell 0.8 kg, Warden Crown Shard 1.5 kg) → วางเป็น pickup ในโลก (`DungeonPartEntry` + `DungeonPartView`) กด E เก็บเข้า `PlayerInventory` (`NetworkList<CarriedMonsterPart>`), นับน้ำหนัก/ความจุ, เกินน้ำหนัก = `TooHeavy` (hook คราฟต์/ปุ๋ย Plan 8)
5. ตาย–ร่าง–ชุบ: HP 0 → `DungeonPlayerStatus.Body` (ของในตัวไม่หาย), กด E ที่ร่างเพื่อแบก (คนละชั้นไม่ได้/แบกได้ทีละร่าง), ร่างตามคนแบกข้ามชั้น (ขึ้น/ลงบันได), วางร่างด้วย R, ถึงทางออกชั้น 1 แล้วกด E ที่ Exit = ชุบ (`ServerReviveCarriedBody`, HP กลับมา 50, ผู้เล่นกลับเป็น InDungeon ชั้น 1 ที่จุดชุบข้าง Exit, ของครบ); คนแบกออกก่อนต้องวางหรือชุบก่อน (`CarryingBody`); ถ้าคนที่เหลือออกหมดโดยทิ้งร่าง → ร่างเป็น `Dead` + `PlayerInventory.ServerDropAllCarried()` (gear/relic/part/potion หายหมด; bag level + mana/stamina คง) แล้วจบวันตามเดิม
6. ไวป์: ทุก participant เป็น `Body` (รวมเล่นคนเดียวตาย) → `DungeonManager.HandleWipe()` → `EconomyManager.ServerTriggerWipe()` (`GameOverReason.Wipe = 3`, ไม่ยึดนา) → `GameOverStarted(Wipe)` → ถ้ามี `LobbyManager` (Phase Playing) จะเข้า `GameOver` overlay "GAME OVER - Party wiped in the dungeon" → auto-return/Return to Lobby → host Start → `ServerStartRound` รีเซ็ตทั้งเกม + `PlayerCombat.ServerResetHp()`; ถ้าไม่มี Lobby (harness) → จบ run, คงสถานะ Night, `economy.ServerRestartRun()` กู้คืนได้เหมือน Plan 6; ตอนไวป์รีเซ็ตกระเป๋า/HP ผู้เล่นที่เชื่อมต่อทุกคนทันที (`ServerResetForNewRound` + `ServerResetHp`)
7. ชั้น 5: บอส `Royal Warden` (Lv 10, HP 120) เกิดที่ marker แรกของ `Room_Finale`; ตายแล้ว `DungeonManager.ServerMarkBossDefeated()` (`BossDefeated` flag replicated) → `DungeonRules.ResolveFinaleAltarPrompt(inDungeon, 5, true)` เปลี่ยนข้อความเป็น "The royal altar hums, waiting for the royal blade." (ยังไม่ actionable — Plan 8 ทำดาบราชวงศ์/ตอนจบ)
8. HUD/ข้อความขั้นต่ำ: `CombatHud` (HP ผู้เล่น, Downed, กำลังแบก+R Drop, HP มอนที่เล็ง), `DungeonHud` แสดงสถานะ `Body` = "Down", prompt ของ `DungeonInteractor` สำหรับแบก/วาง/ชุบ/เก็บชิ้นส่วน/แท่นตื่นแล้ว
9. automated PlayMode tests ใหม่ **50 methods** + แก้เทสต์เดิม 1 method (`DungeonManagerHostTests.Host_MarkDead_...`) + ตรวจรับมือ 2 อินสแตนซ์ + ข้อเสนอประสานทีม (Dr.animal: prefab มอน/บอส/ห้องชั้น 5; lusiO: เสียงต่อสู้/มอน/บอส) — **แผนนี้ไม่แก้โค้ดเกม/ฉาก/prefab จริง** (เขียนเฉพาะไฟล์แผนนี้)

**ไม่อยู่ในแผนนี้:** คราฟต์/สูตร/สกิลไอเทมเต็มรูปแบบ/ปุ๋ยจากชิ้นส่วนมอน/ดาบราชวงศ์/ตอนจบซ่อน (Plan 8 — แผนนี้แค่ hook: ชิ้นส่วนในกระเป๋า/น้ำหนัก + `BossDefeated` + prompt แท่นตื่น), เซฟ/โหลด (Plan 9 — ตอนนี้ "ล้างเซฟทั้งเกม" ของไวป์ = รีเซ็ตสถานะในหน่วยความจำผ่าน Lobby ServerStartRound; Plan 9 ต้องลบ/รีเซ็ตไฟล์เซฟเมื่อ `GameOverReason.Wipe`), อาวุธผู้เล่นระยะไกล/กระสุน/ดาเมจหลายธาตุ/knockback/ระบบทนดาเมจ, monster pathfinding/NavMesh (เดินตรง + leash ในห้อง greybox), แอนิเมชันมอน/โมเดล low-poly จริง/เอฟเฟกต์/เสียงจริง (Plan 10 + lusiO), HUD เต็มรูปแบบ/ปุ่ม UI, บอสหลายเฟส/คอมโบ, การกันโกงขั้นสูง, dedicated server/Relay, world pickup ของ ItemInteractor (ของที่ทิ้งด้วย T)

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- **ห้ามเพิ่ม package** และห้ามแก้ `Packages/manifest.json`; ห้ามแก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests` — มี `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `UnityEngine.UI`, `Unity.InputSystem`, `Unity.InputSystem.TestFramework` อยู่แล้ว) — ห้ามใช้ `Unity.Collections`; struct ที่อยู่ใน `NetworkList` ใช้ `INetworkSerializable` + `IEquatable<T>` แบบเดียวกับ `CarriedRelic`/`DungeonRelicEntry` (Plan 6) — ไม่ส่ง string ผ่าน RPC/NetworkVariable
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรง IP:port พอร์ตดีฟอลต์ **7777**; ไม่มี dedicated server/Relay
- **Server-authoritative (host-authoritative):**
  - สถานะ run ทั้งหมด (ผู้เล่น/สถานะรวมร่าง/คนแบก/ชั้น/relic/part drops/`_bossDefeated`) อยู่ใน `DungeonManager` เท่านั้น (write permission = Server); client ส่งได้แค่เจตนาผ่าน `DungeonManager.Request*` → `[ServerRpc(RequireOwnership = false)]` (ใช้ `rpcParams.Receive.SenderClientId` เป็นผู้กระทำ; `RequestPickupBody(ulong bodyClientId)` ส่ง bodyId ที่เล็ง ไม่ส่ง carrierId) และ `PlayerCombat.RequestAttackServerRpc(Vector3 aimDirection)` (`[ServerRpc]` RequireOwnership = true = เจ้าของตัวละครเท่านั้น)
  - มอนทุกตัวเป็น `NetworkObject` สร้าง/ทำลายโดย server (`MonsterDirector`) เท่านั้น; AI/ดาเมจ/ดรอป ตัดสินบน server ทั้งหมด (`MonsterAgent.Update` return ถ้า `!IsServer`); client แค่อ่าน `NetworkVariable` (hp/maxHp/level/floor/state/monsterId) + `NetworkTransform` (authority Server) — ไม่มี ClientRpc ใดเปลี่ยนสถานะเกม (เหมือน Plan 6)
  - `PlayerCombat` server-only API: `ServerApplyDamage`, `ServerRevive`, `ServerResetHp`, `[ServerRpc] RequestAttackServerRpc`; owner-only input: LMB (`<Mouse>/leftButton>`) ตี; วางร่าง = E (DungeonInteractor เมื่อไม่ได้เล็ง interactable)
  - **ห้ามมีคีย์ลัดฝั่ง client** สำหรับเพิ่ม HP/ชุบ/ฆ่ามอน/ข้ามชั้น; `[ContextMenu]` DEV ถ้ามีต้องเช็ค `Application.isPlaying && IsServer` (แผนนี้ไม่เพิ่ม ContextMenu)
  - **TEST SEAM (server-only, ไม่มี RPC):** `DungeonManager.ServerAddTestParticipant(ulong clientId)` เพิ่ม participant สังเคราะห์ (id ที่ไม่อยู่ใน `ConnectedClientsIds`) เพื่อทดสอบกติกาหลายคน (ร่าง/แบก/ชุบ/ทิ้งร่าง/ไวป์) ในโปรเซสเดียว; id เหล่านี้เก็บใน `HashSet<ulong> _syntheticParticipants` และ **ถูกข้ามใน disconnect sweep ทุกกรณี**; ล้างใน `ServerStartRun`/`ServerEndRun`/`OnNetworkSpawn`; คืน `false` ถ้า `!IsSpawned || !IsServer || !_isActive.Value || มี participant นี้อยู่แล้ว`
- **ผลกระทบต่อเทสต์เดิม (ตรวจแล้ว):**
  - แก้ได้ **ไฟล์เดียว**: `Assets/Tests/PlayMode/DungeonManagerHostTests.cs` — เขียนเมธอด `Host_MarkDead_EndsNightWhenAllOut_AndTeleportsHome` ใหม่เป็น `Host_MarkDead_SoloPlayer_BecomesBody_AndWipes` (ดู Task 3) เพราะ Plan 7 เปลี่ยนความหมาย "ตายเดี่ยว = ไวป์" ตาม GDD
  - `Assets/Tests/PlayMode/DungeonHudTests.cs` (`Hud_BoundToDungeon_...` เรียก `ServerMarkDead(host)` เดี่ยว) **ไม่ต้องแก้** — harness มี economy แต่ไม่มี Lobby: หลังตาย → ไวป์ → `economy.ServerTriggerWipe()` → HandleWipe เรียก `ServerEndRun()` เอง → run จบทันที, HUD แสดง `Floor: -` / `Not in dungeon` เหมือนเดิม; **ห้ามเปลี่ยนลำดับ/เงื่อนไขจน assertion เดิมพัง**
  - `DungeonRunViewTests` (harness มี `DungeonRunView` แต่ `NetworkManager` ไม่ได้ register prefab มอน) → `MonsterDirector.TrySpawnForActiveRun()` ต้อง preflight เจอ prefab ไม่ได้ลงทะเบียน → `Debug.LogWarning(...)` ครั้งเดียวต่อ run + mark ว่า spawn แล้ว (ไม่ retry ทุกเฟรม) + ไม่ spawn — **ห้ามใช้ `Debug.LogError` ในเส้นทางนี้** (Unity Test Framework ทำให้เทสต์พังเมื่อมี LogError)
  - `DungeonInteractorTests.Interact_FinaleAltar_ShowsSealedPrompt_NotActionable` (บอสยังไม่ตาย) ต้องยังได้ `"The royal altar is silent."`; `DungeonRulesTests` (2-arg `ResolveFinaleAltarPrompt(true,5)`, `IsOut(Dead)`, `AllPlayersOut`, `FormatStatusLine(Dead)="Dead"`) ต้องผ่านเหมือนเดิม
  - `DungeonSceneTests` / `DayNightSceneTests` / `EconomySceneTests` / `FarmSceneTests` / `ItemSceneTests` / `CoopSceneTests` / `LobbySceneTests` / `AudioSceneTests` ต้องผ่านหลัง rebuild ฉาก: มอนเกิดเฉพาะห้อง `Combat`/`Finale` (ไม่เกิดใน `Entrance`/`Start`/`Stairs`/`Treasure`), aggro ≤ 6.5 ม., leash ≤ 5.5 ม. → ผู้เล่นที่ยืนจุดเกิด/จุดบันได (ห่างห้อง Combat ที่ใกล้สุด ≥ 10 ม.) ไม่ถูกโจมตีระหว่างเทสต์เดิม
- **ห้ามแตะไฟล์ของเพื่อนร่วมทีม:** ห้ามแก้/ย้าย/ลบทุกไฟล์ใน `Assets/Scripts/Audio/` และ `Assets/Editor/AudioNetPrefabBuilder.cs`; `Assets/Editor/CoopTestSceneBuilder.cs` มี block เสียง + เศรษฐกิจ + ไอเทม + ดันเจี้ยน + lobby — **ห้ามเขียนทับ/ลบ/สลับบรรทัดเดิมทุกบรรทัด** แผนนี้แทรก block "Plan 7" ต่อท้าย block lobby เท่านั้น (หลัง `lobbyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน `EditorSceneManager.MarkSceneDirty(scene);`) และต้องเรียก builder prefab ก่อน (ดู Task 7)
- **ไฟล์เดิมที่แก้ได้ (เฉพาะที่ระบุใน File Structure):** runtime: `Assets/Scripts/Dungeon/DungeonTypes.cs`, `DungeonRules.cs`, `DungeonManager.cs`, `DungeonInteractor.cs`, `DungeonRunView.cs`; `Assets/Scripts/Items/PlayerInventory.cs`; `Assets/Scripts/Economy/EconomyTypes.cs`, `EconomyRules.cs`, `EconomyManager.cs`; `Assets/Scripts/Lobby/LobbyRules.cs`, `LobbyManager.cs`; `Assets/Scripts/Player/FirstPersonController.cs` (เพิ่ม `SpeedMultiplier` เท่านั้น); editor: `Assets/Editor/NetworkPlayerPrefabBuilder.cs`, `DungeonManagerPrefabBuilder.cs`, `CoopTestSceneBuilder.cs` (append-only block); **ห้ามแก้ไฟล์ runtime/editor/เทสต์อื่นทั้งหมด** (`DayNight/*`, `Farm/*`, `Items/*` อื่น ๆ, `Network/*`, `Audio/*`, `LobbyHud.cs`, `LobbyBootstrap.cs`, `DungeonHud.cs`, `DungeonBootstrap.cs`, `DungeonAgent.cs`, `DungeonRoomBuilder.cs`, และเทสต์เดิมทุกไฟล์ยกเว้นที่ระบุ); ฉาก `Coop_Test.unity` และ prefab ทั้งหมดสร้างใหม่ผ่าน builder เท่านั้น (ห้ามแก้มือ)
- **ชนิด/ค่า/สูตร/ข้อความที่ pin (อยู่ใน `CombatTypes.cs`, `CombatRules.cs`, `MonsterRules.cs`, `DungeonRules.cs`, `DungeonTypes.cs`):**
  - `enum MonsterKind : byte { None = 0, ManaSlime = 1, StormBird = 2, WaterCrab = 3, RoyalWarden = 4 }`
  - `enum MonsterSkillKind : byte { None = 0, ManaBite = 1, GustBolt = 2, WaterJet = 3, RoyalSlam = 4, BloodNova = 5 }`
  - `enum MonsterAiState : byte { Patrol = 0, Chase = 1, Attack = 2, Return = 3, Dead = 4 }`
  - `enum MonsterPartKind : byte { None = 0, ManaSlimeGel = 1, StormFeather = 2, WaterCrabShell = 3, WardenCrownShard = 4 }`
  - `enum AttackResult : byte { Ok = 0, NotServer = 1, NotActive = 2, NotAllowed = 3, OnCooldown = 4, CarryingBody = 5, Miss = 6 }`
  - `DungeonPlayerStatus` เพิ่ม **`Body = 4`** (ค่าเดิม None=0, InDungeon=1, Extracted=2, Dead=3 ห้ามเปลี่ยน); `Dead` = "ทิ้งร่าง/ออกจาก run แบบตายแล้ว (มือเปล่า)"; `Body` = "เป็นร่างในดัน ช่วยได้"; `IsOut(status)` = Extracted หรือ Dead เท่านั้น (Body ไม่ out)
  - `DungeonPlayerEntry` เพิ่ม field `public ulong CarrierClientId;` + `public const ulong NoCarrier = ulong.MaxValue;`; ctor `DungeonPlayerEntry(ulong clientId, int floor, DungeonPlayerStatus status, ulong carrierClientId = NoCarrier)` (3-arg เดิมต้องคอมไพล์ได้); `NetworkSerialize` serialize `CarrierClientId` ต่อท้าย; `Equals`/`GetHashCode` รวม `CarrierClientId`
  - `DungeonActionResult` ต่อท้าย: `InvalidBody = 22, BodyTaken = 23, AlreadyCarrying = 24, NotCarrying = 25, CarryingBody = 26, InvalidPart = 27, PartTaken = 28` (ค่าเดิม 0..21 ห้ามเปลี่ยน)
  - `DungeonPromptKind` ต่อท้าย: `Body = 7, Part = 8, Revive = 9`
  - `CombatRules` (static): `MaxHp = 100f`, `StartingHp = 100f`, `MeleeDamage = 6f`, `MeleeRange = 2.6f`, `MeleeConeDegrees = 70f` (กรวยเต็ม; ครึ่งมุม 35°), `AttackCooldownSeconds = 0.45f`, `ReviveHp = 50f`, `CarrySpeedMultiplier = 0.65f`, `ManaSlimeManaDrain = 10f`, `BodyFollowDistance = 0.9f`, `TargetLookRange = 10f`, `TargetLookConeDegrees = 25f`, `DownedText = "You are down - a teammate must carry you to the Floor 1 exit"`
  - `DungeonRules` เพิ่ม: `BodyStatusText = "Down"` (`FormatStatusLine(Body)` → `"Down"`, `FormatFloorLine(Body, n)` → `"Floor: -"`), `AltarAwakenedText = "The royal altar hums, waiting for the royal blade."`, `ReviveSpawnLocal = new Vector3(3.5f, 0.05f, 3.2f)`, `ReviveSpawnYaw = 0f`, `ReviveSpawnPosition(layout)` = เซลล์ start ของ layout (Entrance ชั้น 1) + `ReviveSpawnLocal`
  - `MonsterRules` (static): `MaxLevel = 10`, `BloodNovaRange = 5.5f`, `WaterJetHalfAngleDegrees = 30f`, `PatrolSpeedFactor = 0.4f`, `BossPatrolFraction = 0.35f`, `PatrolFraction = 0.5f`, `DropHeightOffset = 0.3f`, `PartPickupPrefabPath = "Dungeon/Rooms/MonsterPartPickup"`, `MonsterPrefabResourceFolder = "Network/Monsters"`
  - ตาราง definition ที่ `MonsterCatalogBuilder` สร้างเป็น `Assets/Resources/Monsters/{mana_slime,storm_bird,water_crab,royal_warden}.asset` (Id เรียง ordinal → indexPath 0=mana_slime, 1=royal_warden, 2=storm_bird, 3=water_crab):

    | Field | ManaSlime | StormBird | WaterCrab | RoyalWarden |
    |---|---|---|---|---|
    | Id | `mana_slime` | `storm_bird` | `water_crab` | `royal_warden` |
    | DisplayName | `Mana Slime` | `Storm Bird` | `Water Crab` | `Royal Warden` |
    | Kind | ManaSlime | StormBird | WaterCrab | RoyalWarden |
    | Skill | ManaBite | GustBolt | WaterJet | RoyalSlam |
    | BaseHp / HpPerLevel | 10 / 2 | 8 / 2 | 14 / 3 | 120 / 0 |
    | BaseDamage / DamagePerLevel | 6 / 1 | 5 / 1 | 7 / 1 | 10 / 1 |
    | MoveSpeed | 1.8 | 3.6 | 1.6 | 2.2 |
    | AttackRange | 1.8 | 7.0 | 5.0 | 2.8 |
    | AttackIntervalSeconds | 1.4 | 2.0 | 2.4 | 2.2 |
    | WindupSeconds | 0.25 | 0.45 | 0.6 | 0.5 |
    | AggroRange | 6.0 | 6.5 | 6.0 | 8.0 |
    | LeashRange | 5.5 | 5.5 | 5.5 | 6.5 |
    | DropPart | ManaSlimeGel | StormFeather | WaterCrabShell | WardenCrownShard |
    | DropMin / DropMax / DropChance | 1 / 2 / 1.0 | 1 / 1 / 0.75 | 1 / 2 / 0.75 | 1 / 2 / 1.0 |

  - สูตร: `MaxHp(def, level) = BaseHp + HpPerLevel * (clamp(level,1,10) - 1)`; `Damage(def, level) = BaseDamage + DamagePerLevel * (clamp(level,1,10) - 1)`; `SkillDamageMultiplier(BloodNova) = 1.5f`, อื่น ๆ `1f`; `SkillDamage = Damage * SkillDamageMultiplier`; `LightHitsToKill(def, level) = CeilToInt(MaxHp(def, level) / CombatRules.MeleeDamage)` → slime Lv2=12HP→2 ที, Lv4=16→3, bird Lv6=18→3, Lv8=22→4, crab Lv8=35→6, royal warden Lv10=120→20
  - ชิ้นส่วนมอน (`PartDisplayName` / `PartWeight`): ManaSlimeGel `"Mana Slime Gel"` 0.5 kg; StormFeather `"Storm Feather"` 0.25 kg; WaterCrabShell `"Water Crab Shell"` 0.8 kg; WardenCrownShard `"Warden Crown Shard"` 1.5 kg; None `""` 0 kg
  - spawn: `MonsterCountForRoom(Combat)=2`, `(Finale)=1`, อื่น ๆ `0`; `MonsterKindForSpawn(floor, slot)`: floor ≤ 2 → ManaSlime; floor == 3 → slot 0 = ManaSlime, slot 1 = StormBird; floor == 4 → slot 0 = StormBird, slot 1 = WaterCrab; floor ≥ 5 → RoyalWarden; `MonsterLevelForSpawn = DungeonRules.MonsterLevelForFloor(floor)` → จำนวนต่อ run: ชั้น 1 = 4 slime, ชั้น 2 = 6 slime, ชั้น 3 = 3 slime + 3 bird, ชั้น 4 = 4 bird + 4 crab, ชั้น 5 = 1 RoyalWarden = **25 ตัว**, `MonsterId` (ushort) เรียง 0..24 ตาม (floor ascending → cellIndex ascending → slot ascending เฉพาะห้องที่มีมอน)
  - `HitRadius(MonsterKind)`: ManaSlime 0.5, StormBird 0.5, WaterCrab 0.7, RoyalWarden 1.2, None 0; `PatrolTarget(kind, spawn, roomCenter) = Lerp(spawn, roomCenter, kind==RoyalWarden ? 0.35f : 0.5f)` โดย y = spawn.y; `MonsterPrefabNameFor`: `Monster_ManaSlime`, `Monster_StormBird`, `Monster_WaterCrab`, `Monster_RoyalWarden`; resource path = `"Network/Monsters/" + name`
  - สกิล: `ChooseSkill(def, distance)`: RoyalWarden → `≤ AttackRange(2.8)` RoyalSlam, `≤ BloodNovaRange(5.5)` BloodNova, ไม่งั้น None; อื่น ๆ → `distance ≤ AttackRange ? def.Skill : None`; `AttackTriggerRange(def)` = RoyalWarden ? `max(BloodNovaRange, AttackRange)` : `AttackRange`; `SkillHits(skill, monsterPos, monsterForward, targetPos, def)` (ระยะ XZ): ManaBite `≤ def.AttackRange`; GustBolt `≤ def.AttackRange`; WaterJet `≤ def.AttackRange` และมุมระหว่าง forward กับทิศไปเป้า (XZ) `≤ 30°`; RoyalSlam `≤ def.AttackRange`; BloodNova `≤ 5.5` (ทุกทิศ); None/def null → false; `HorizontalDistance(a,b)` = ระยะ XZ; `HorizontalAngleDegrees(forward, direction)` = มุม XZ (ถ้าเวกเตอร์ใดเกือบศูนย์ → 0)
  - drop: `NextRandom(ref uint state)` = xorshift32 (`if state==0 → 0x9E3779B9u; state ^= state<<13; state ^= state>>17; state ^= state<<5; return state;`); `RollDropCount(def, runSeed, monsterId)`: ถ้า def null / DropPart None / DropMin ≤ 0 → 0; `uint state = unchecked((uint)runSeed * 2654435761u + (uint)monsterId * 40503u + 0x9E3779B9u); uint a = NextRandom(ref state); uint b = NextRandom(ref state); int threshold = Clamp(RoundToInt(Clamp01(DropChance)*100), 0, 100); if ((int)(a % 100u) >= threshold) return 0; int min = DropMin; int max = Max(min, DropMax); return min + (int)(b % (uint)(max - min + 1));`
  - ข้อความ/prompt ที่ pin (`CultureInfo.InvariantCulture`):
    - `CombatRules.FormatHpLine(hp, maxHp)` → `"HP: {0}/{1}"` (ceil ของ max(0,ค่า))
    - `CombatRules.ResolveBodyPrompt(inDungeon, localFloor, bodyFloor, bodyExists, bodyIsBody, bodyPlayerNumber, carrierAlreadyCarrying)`: body ไม่มี/ไม่ใช่ Body/เลข ≤ 0 → None; `!inDungeon || localFloor != bodyFloor` → None; `carrierAlreadyCarrying` → `DungeonPrompt(true, Body, AlreadyCarrying, "Already carrying a body")`; ปกติ → `DungeonPrompt(true, Body, Ok, "Carry Player {n}'s body: [E]")`
    - `CombatRules.CarryHintText(n)` → `"Carrying Player {n}'s body - [E] Drop"`
    - `DungeonRules.ResolveExitPrompt(inDungeon, floor)` เดิมคงไว้; overload `ResolveExitPrompt(bool inDungeon, int floor, bool carryingBody, int carriedPlayerNumber)`: ถ้า `inDungeon && carryingBody && floor == 1 && carriedPlayerNumber > 0` → `DungeonPrompt(true, Revive, Ok, "Revive Player {n} at the shrine: [E]")`; ไม่งั้นเรียก 2-arg เดิม
    - `MonsterRules.ResolvePartPrompt(taken, inDungeon, partFloor, playerFloor, kind, count, weight, capacity)`: taken/!inDungeon/kind None/count ≤ 0/คนละชั้น → None; `weight + PartWeight(kind)*count > capacity + ItemRules.WeightEpsilon` → `DungeonPrompt(true, Part, TooHeavy, "Monster part: Too heavy (carry {next:0.0}/{capacity:0.0})")`; ปกติ → `DungeonPrompt(true, Part, Ok, "Take {PartDisplayName} x{count} ({total:0.0} kg): [E]")`
    - `MonsterRules.FormatMonsterHpLine(displayName, level, hp, maxHp)` → `"{displayName} Lv {level}: HP {ceil(max(0,hp))}/{ceil(max(0,maxHp))}"`
    - `DungeonRules.ResolveFinaleAltarPrompt(inDungeon, floor)` (2-arg เดิม) → delegate ไป `ResolveFinaleAltarPrompt(inDungeon, floor, false)`; 3-arg: `!inDungeon || floor != 5` → None; `!bossDefeated` → `DungeonPrompt(true, FinaleAltar, NotActive, FinaleAltarText)` (`"The royal altar is silent."`); `bossDefeated` → `DungeonPrompt(true, FinaleAltar, NotActive, AltarAwakenedText)`
    - `EconomyRules.GameOverMessage(GameOverReason.Wipe)` → `"GAME OVER - The party was wiped in the dungeon"`; `LobbyRules.FormatGameOverTitle(GameOverReason.Wipe)` → `"GAME OVER - Party wiped in the dungeon"`
  - `DungeonPartEntry` fields: `ushort DropId; MonsterPartKind PartKind; byte Floor; ushort Count; Vector3 Position; bool Taken;` ctor `(int dropId, MonsterPartKind partKind, int floor, int count, Vector3 position, bool taken = false)` (clamp dropId 0..65535, floor 1..5, count ≥ 0); `NetworkSerialize` serialize ทุก field (`Position` ด้วย `serializer.SerializeValue(ref Position)`; ถ้าเวอร์ชัน NGO ไม่รองรับให้ serialize `float x/y/z` แยกทีละตัว)
  - `CarriedMonsterPart` fields: `MonsterPartKind PartKind; ushort Count;` ctor `(MonsterPartKind kind, int count)` (count clamp ≥ 0)
- **เครื่องมือ/เครื่อง:** RAM 16GB — ก่อน rebuild prefab/ฉาก หรือรันเทสต์ ให้ตรวจ `unity status` ว่า Editor ว่าง (โหมด Play หยุดอยู่, ฉากไม่ dirty/บันทึกแล้ว) และห้ามเปิด Unity instance ซ้อน; ใช้ `unity status/open/command/capture`; คำสั่ง `unity test --mode PlayMode --filter <class> -o TestResults/<ชื่อ>.xml` ใช้ได้เมื่อไม่มี Editor อื่นเปิดโปรเจกต์เดียวกัน (batchmode); เรียก builder/prefab ด้วยเมนูใน Editor หรือ `unity command` ถ้ามีคำสั่งเรียกเมนู; **ห้ามสั่ง `unity close` กับ Editor ของเพื่อนร่วมทีม/ของเจ้าของที่เปิดอยู่**
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-plan7/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; ไฟล์ runtime ใหม่ทั้งหมดอยู่ใน `Assets/Scripts/Combat/` (ยกเว้นที่ระบุ), editor ใหม่อยู่ใน `Assets/Editor/`
- UI ใช้ legacy uGUI (`Text`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; `CombatHud` ไม่มีปุ่ม/InputField จึงไม่สร้าง EventSystem; ใช้ `Time.deltaTime`/`Time.time` ตามสไตล์เดิม; ตัวเลขทุกอันใช้ `CultureInfo.InvariantCulture`; ข้อความ UI/label เป็นภาษาอังกฤษ (ฟอนต์ไม่มี glyph ไทย — เหมือน Plan 6/6.5)
- ทุกชื่อคลาส/เมธอด/field/ค่า/ชื่อ GameObject/ข้อความ/ชื่อ prefab/ชื่อ asset/ชื่อ path ที่ระบุในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — เทสต์เดิมล่าสุด **404/404** (ณ ตรวจรับ Plan 6.5; อาจมีเทสต์ของเพื่อนร่วมทีม/แก้ minor lobby เพิ่มระหว่างทาง ให้ดูรายงานล่าสุด) + **50 test methods ใหม่** (Task 1: 12, Task 2: 5, Task 3: 11 [7 ใหม่ + 4 ใหม่], Task 4: 4, Task 5: 6, Task 6: 9 [4+3+2], Task 7: 3) — ตัวเลขรวมต้องไม่น้อยกว่า (จำนวน passed ล่าสุดก่อน Plan 7) + 50 และห้ามมี failed/skipped ในกลุ่มที่เพิ่มใหม่; **ไม่นับ method เดิมที่ถูกเขียนใหม่ (`Host_MarkDead_...`) เป็นของใหม่** (จำนวนรวมเท่าเดิม)

## Review Focus

1. **ตายคนเดียว ≠ จบวัน, ตายทั้งทีม = ไวป์ครั้งเดียว, ทิ้งร่าง = มือเปล่า** — ตายรายคนต้องกลายเป็น `Body` (ยังอยู่ชั้นเดิม, run ยังเดิน, เพื่อนที่ยัง InDungeon ไม่ถูกบังคับจบวัน); เมื่อไม่มีใคร InDungeon แล้ว: ถ้าทุกคนเป็น Body (รวมคนเดียว) → ไวป์ → `economy.IsGameOver == true`, `GameOverReason == Wipe`, `WipeStarted`/`RunEnded` ครั้งเดียว, ไม่ยึดนา, ไม่เลื่อนเป็น Day ถ้าไม่มี Lobby; ถ้ามี Extracted ปน → ร่างที่เหลือเป็น Dead + ของในตัวหาย (`PlayerLeftBehind`) แล้วจบวันตามปกติ — `DungeonBodyReviveTests.Host_MarkDead_BecomesBody_NotOut_AndBlocksExtract`, `Host_LeftBehindBody_LosesCarriedItems_WhileEscapedKeepsTheirs`, `Host_BodyAbandoned_WhenNightForceEnded_AndEventsFireOnce`, `DungeonWipeTests.Host_Wipe_WithoutLobby_SetsGameOverWipe_EndsRun_KeepsNight`, `Host_TwoPlayers_AllDownWipes_ButOneDownOneEscapedAbandonsOnly`, `Host_TriggerWipe_Validation_Idempotence_AndMessages`, `DungeonManagerHostTests.Host_MarkDead_SoloPlayer_BecomesBody_AndWipes` (แก้เดิม)
2. **แบก/ลาก/ข้ามชั้น/ชุบ/ออกขณะแบก** — กด E ที่ร่างได้เฉพาะคนละชั้นเดียวกัน + ยังไม่ถูกแบก + คนแบกยังไม่แบกใคร; ร่างตามชั้นของคนแบกทุกครั้งที่ขึ้น/ลงบันได; คนแบกตาย/หลุด → ร่างหลุดจากคนแบกที่ชั้นนั้น; ชุบได้เฉพาะคนแบกอยู่ชั้น 1 → ร่างกลับ InDungeon ชั้น 1 + HP 50 + อยู่จุดชุบข้าง Exit + ของครบ; `ServerExtract` ขณะแบก → `CarryingBody` โดยไม่เปลี่ยนสถานะ; วางด้วย `ServerDropBody` (`NotCarrying` ถ้าไม่ได้แบก) — `DungeonBodyReviveTests.Host_PickupBody_Validates_AndCarries`, `Host_CarriedBody_FollowsFloors_AndIsDroppedWhenCarrierDies`, `Host_ReviveCarriedBody_RequiresFloor1AndCarrying_RevivesInPlace`, `CombatRulesTests.ResolveExitPrompt_CarryingBody_OnFloor1_UsesRevivePrompt`, `PlayerCombatTests.Host_ReviveAndReset_WorkServerOnly`, `CombatInteractorTests.Interact_BodyAndExit_ReviveFlow`
3. **ต่อสู้ server-authoritative + ค่าที่ pin + มอนไม่รบกวนเทสต์/ผู้เล่นจุดเกิด** — ตีเบา 6 ดาเมจ: slime Lv2 (12 HP) ตาย 2 ที, Lv4 (16) 3 ที; ตีซ้ำก่อน 0.45 วิ → `OnCooldown`; ตีไม่โดน → `Miss`; แบกอยู่ → `CarryingBody`; มอนโจมตีตามสกิล/ระยะ/กรวย/ทิศ + windup + cooldown, slime ดูดมานา 10, มอนเกิดเฉพาะห้อง Combat/Finale (25 ตัว/run, Lv 2/4/6/8/10), ไม่ไล่เกิน leash และกลับจุดเกิด, ไม่มีมอนในห้อง Entrance/Start ทำให้เทสต์ฉากเดิมไม่ถูกโจมตี — `CombatRulesTests.PlayerHpAndMelee_Constants_ArePinned`, `MonsterRulesTests.Scaling_ByFloorLevel_MatchesPinnedStats`, `SkillSelection_And_HitChecks`, `MonsterDirectorTests.Host_RunStart_SpawnsMonsters_ByRoomKindAndLevel`, `Host_Slime_Chases_Attacks_DrainsMana_AndLeashesBack`, `Host_DeeperMonsters_UseTheirSkills_OnPlayer`, `Host_PlayerMelee_KillsLowLevelMonster_DropsPart_AndPickupWorks`, `PlayerCombatTests.Host_Spawn_HpIsFull_AndDamageReduces_AtZeroCallsServerMarkDead` + รัน `DungeonSceneTests`/`DungeonRunViewTests` เดิม
4. **ชิ้นส่วนมอน: น้ำหนักพอดี/หนักเกิน, ทิ้งร่าง/รีเซ็ตรอบ, deterministic** — น้ำหนักชิ้นส่วนบวกใน `PlayerInventory.Weight` และเช็คกับ `Capacity + WeightEpsilon` (พอดี 10.0/10 ผ่าน, 10.5/10 → `TooHeavy` ไม่ mark Taken/ไม่เพิ่มของ); เก็บซ้ำ → `PartTaken`; คนละชั้น → `NotOnFloor`; drop roll ซ้ำได้ค่าเดิมทุกครั้งสำหรับ (runSeed, monsterId) เดียวกัน; `ServerDropAllCarried` ล้าง gear/relic/part/potion แต่คง bag level + mana/stamina; `ServerResetForNewRound` ล้างรวม parts — `PlayerInventoryCombatTests.Host_MonsterParts_StackByKind_CountAndWeight`, `Host_MonsterParts_CountTowardCapacity_AndTooHeavy`, `Host_DropAllCarried_ClearsItemsRelicsPartsPotions_KeepsManaStaminaBag`, `Host_DrainMana_ClampsAtZero_AndRejectsNonServer`, `Host_ResetForNewRound_ClearsParts_AndRestoresDefaults`, `DungeonBodyReviveTests.Host_PartDrop_AddPickupTooHeavyAndTaken`, `MonsterRulesTests.Drops_AreDeterministic_AndBounded`, `MonsterPartPrompts_UseWeightAndCapacity`
5. **บอส/แท่นชั้น 5 + HUD/Interactor + ฉาก/prefab เดิมไม่พัง** — บอส 1 ตัวที่ชั้น 5 (`Royal Warden` Lv10 120HP) ใช้ RoyalSlam ≤2.8 ม. และ BloodNova ≤5.5 ม.; ตาย → `BossDefeated` true ครั้งเดียว + ชิ้นส่วน WardenCrownShard + prompt แท่น "The royal altar hums, waiting for the royal blade." (ยังไม่ actionable, บอสยังไม่ตาย = ข้อความเดิม); `CombatHud` ซ่อนเมื่อไม่ผูก/ไม่มี host; `MonsterDirector` ไม่ LogError เมื่อ prefab มอนไม่ได้ register (harness เดิม); หลัง rebuild ฉาก wiring ของเสียง/เศรษฐกิจ/ฟาร์ม/ไอเทม/ดันเจี้ยน/lobby ยังครบ — `MonsterDirectorTests.Prefabs_MonsterPrefabs_AndPartPickup_ExistWithContract`, `Host_Boss_UsesSlamAndNova_AndDyingUnlocksAltar`, `CombatRulesTests.DungeonRules_BodyStatus_ReviveSpawn_AltarAwakened`, `CombatInteractorTests.Interact_Altar_AfterBossDefeated_ShowsAwakenedPrompt_StillNotActionable`, `CombatHudTests` (4), `CombatInteractorTests` (3), `CombatRunViewTests` (2), `CombatSceneTests` (3), `DungeonRunViewTests`/`DungeonSceneTests`/`AudioSceneTests` (เดิม)

## จุดต่อยอดกับ Plan 8–10 (ออกแบบไว้ในแผนนี้แล้ว)

- **Plan 8 — คราฟต์/สกิล/ดาบราชวงศ์/ตอนจบ:** ชิ้นส่วนมอนอยู่ใน `PlayerInventory._parts` (`MonsterPartKind` + `CountOfPart(kind)` + `MonsterRules.PartWeight/PartDisplayName`) → โต๊ะทำงานใช้เป็นวัตถุดิบ (ยาพลังมานาจาก ManaSlimeGel, ปุ๋ยจากชิ้นส่วน ฯลฯ โดยเรียก `FarmManager.ServerAddFertilizer` เดิม); ชื่อสกิล/ข้อมูลมอนอยู่ใน `MonsterDefinition` (เพิ่ม SO/asset ได้ผ่าน `MonsterCatalogBuilder`), สกิลไอเทมที่ได้จากมอนใช้ `MonsterKind`/`MonsterSkillKind` เป็นที่มา; แท่นราชวงศ์: `DungeonManager.BossDefeated` + `DungeonRules.ResolveFinaleAltarPrompt(inDungeon, 5, bossDefeated)` → Plan 8 เปลี่ยน branch `bossDefeated == true` ให้ actionable (ให้ดาบ/ตัดฉากจบ) และเพิ่ม `DungeonPromptKind`/end state; `ServerMarkBossDefeated` เป็นเงื่อนไขบังคับก่อนใช้แท่น; ส่วนต่อขยาย: `DungeonManager.BossDefeated` event + `MonsterDirector.MonsterDied` ใช้เป็นจุดเล่นเฟกต์จบฉาก
- **Plan 9 — เซฟ/โหลด:** สถานะถาวรใหม่ที่ต้องเซฟ: `PlayerInventory._parts` (kind+count ต่อ stack) และ bag level ที่คงอยู่หลังทิ้งร่าง; **เมื่อ `EconomyManager.GameOverReason == GameOverReason.Wipe` ต้องลบ/รีเซ็ตไฟล์เซฟทั้งเกม** (GDD "ล้างเซฟทั้งเกม เริ่มใหม่ตั้งแต่ต้น") — ตอนนี้ยังไม่มีเซฟ จึงเทียบเท่า Lobby `ServerStartRound`; สถานะชั่วคราวต่อคืนของ Plan 7 (`_parts` drops, `_players` CarrierClientId, `_bossDefeated`, `MonsterDirector/_monsters`) ไม่ต้องเซฟ (สร้างใหม่จาก `RunSeed`); drop roll deterministic จาก `(RunSeed, MonsterId)`
- **Plan 10 — HUD เต็ม/ศิลป์/เสียง/สมดุล:** ค่าตัวเลขสมดุลทั้งหมดอยู่ใน `MonsterCatalogBuilder` (stats) + `CombatRules`/`MonsterRules` (ผู้เล่น/ชิ้นส่วน/สูตร) ที่เดียว; แทน greybox prefab มอน/part pickup/visual ด้วย low-poly; world-space health bar/แอนิเมชันมอน; เสียง/เอฟเฟกต์ผูกกับ events (`MonsterAgent.Damaged/Died/AttackStarted/AttackHit`, `MonsterDirector.MonsterDied/AttackPerformed`, `PlayerCombat.DamageTaken/Died/Revived`, `DungeonManager.PlayerDowned/PlayerRevived/BodyPickedUp/BodyDropped/PlayerLeftBehind/BossDefeated/WipeStarted/PartDropAdded/PartTaken`); เปลี่ยน prompt/HUD เป็นไทย + ฟอนต์ไทย; กันโกงขั้นสูง (ตรวจตำแหน่ง/aim ฝั่ง server ให้แน่นขึ้น)

## ข้อเสนอประสานทีม (แจ้ง Dr.animal / lusiO)

- **Dr.animal (environment/prefab มอน/บอส/ห้องชั้น 5):**
  - prefab มอนอยู่ที่ `Assets/Resources/Network/Monsters/{Monster_ManaSlime,Monster_StormBird,Monster_WaterCrab,Monster_RoyalWarden}.prefab` + `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab` สร้างโดย `MonsterPrefabBuilder` (เมนู `ChromaDemo/Combat/Rebuild Monster Prefabs`) — **contract ที่ต้องคง:** (1) root มี `NetworkObject` + `NetworkTransform` (AuthorityMode = Server, Interpolate = true) + `MonsterAgent` (`kind` ตรงกับชนิด) — prefab ต่อชนิดใช้ root เดียว ไม่มี NetworkObject ซ้อน; (2) visual เป็นลูก `Body` (ไม่มี collider ก็ได้ — การต่อสู้ใช้ระยะ/มุมจาก transform ฝั่ง server + HUD ใช้ระยะ/มุมจากกล้อง; ไม่มี Rigidbody/CharacterController); (3) ค่า kind/stats มาจาก `MonsterDefinition` asset ใน `Resources/Monsters/*.asset` ไม่ใช่ใน prefab; (4) `MonsterPartPickup` มี `DungeonPartView` + `BoxCollider` (non-trigger) บน root; (5) เปลี่ยนโมเดล/วัสดุ/ขนาดได้เต็มที่ (แนะนำ maintain ความสูง/ความกว้างใกล้เคียง greybox: slime ~1.1 ม., bird ~1.6 ม., crab ~1.4×0.8×1.0, boss ~2.6 ม. เพื่อให้ `HitRadius`/`BodyFollowDistance` ยังสมเหตุสมผล)
  - ชั้น 5 (`Room_Finale`) ขยายเป็นด่านบอส/ท้องพระโรงได้ (เช่น เพิ่มพื้นที่/เสา/แท่น) โดยคง marker/component เดิม: `SpawnPoint`, `Altar` (`DungeonFinaleAltarView` + BoxCollider), `StairsUp` (`DungeonStairsView` Up), `Markers/MonsterSpawn_0..2` (บอสเกิดที่ `MonsterSpawn_0` = ตำแหน่ง local (-2,0,2) ตาม `DungeonRoomBuilder.MonsterSpawnLocals`) และอย่าเปลี่ยนขนาดห้อง 12×12/จุดเกิด (`DungeonRules.SpawnLocal = (0,0.05,-3)`) โดยไม่บอก — `MonsterRules.LeashRange` 6.5 และ `AttackTriggerRange` 5.5 อิงห้องขนาดนี้; `DungeonRoomBuilder.cs` ไม่อยู่ในรายการแก้ของแผนนี้ (ถ้าจะย้าย marker ให้คงพิกัดเดิมหรือแจ้งให้ปรับ `MonsterRules`
  - `CoopTestSceneBuilder.cs` แทรก block Plan 7 ต่อท้าย block lobby โดยคงทุกบรรทัดเดิม — ถ้าแก้ builder ภายหลังขอให้คง block เดิมและ block Plan 7 เช่นกัน
- **lusiO (เสียงต่อสู้/มอน/บอส — แผนนี้ไม่แตะ `Assets/Scripts/Audio/*` และ `AudioNetPrefabBuilder.cs`):**
  - จุดผูกเสียงที่แนะนำ (server-side events บน component ที่ spawn แล้ว): `MonsterAgent.AttackStarted(agent, skill, targetClientId)` → เสียง windup/คำรามตามชนิด/สกิล (3D ที่ `agent.transform.position` ผ่าน `AudioNet` เดิม), `MonsterAgent.AttackHit(agent, skill, targetClientId, damage)` → เสียงโดน, `MonsterAgent.Damaged(agent, attackerClientId, amount, hpAfter)` → hit tick, `MonsterAgent.Died(agent, killerClientId)`/`MonsterDirector.MonsterDied(monsterId, kind, floor, killer, position)` → เสียงมอนตาย (2D/3D), `MonsterDirector.AttackPerformed(attackerClientId, hit)` → เสียงตีเบา/พลาด (2D เมื่อ attacker == local), `PlayerCombat.DamageTaken(clientId, amount, hpAfter)` → เสียงเจ็บ (2D เมื่อ clientId == local), `PlayerCombat.Died(clientId)` → เสียงล้ม, `PlayerCombat.Revived(clientId)` → เสียงคืนชีพ, `DungeonManager.PlayerDowned/PlayerRevived/BodyPickedUp/BodyDropped/PlayerLeftBehind/BossDefeatedEvent/WipeStarted/PartDropAdded/PartTaken` → เสียงแบก/วาง/ชุบ/บอสตาย/ไวป์/เก็บชิ้นส่วน; **ทุก event เป็น server-side บน server** (ฟังจาก `AudioDirector`/binder ฝั่ง host หรือส่งผ่าน `AudioNet` เดิมตามรูปแบบ `DungeonAudioTests`)
  - เสนอ `SfxId` ใหม่ (reserved ต่อจาก Dng* = 50..53 โดยไม่ renumber ของเดิม): `CmbSwing = 60, CmbHit = 61, CmbPlayerHurt = 62, CmbPlayerDown = 63, CmbRevive = 64, CmbBodyPickup = 65, CmbBodyDrop = 66, CmbPartPickup = 67, CmbWipe = 68, MonSlimeBite = 70, MonSlimeDie = 71, MonBirdGust = 72, MonBirdDie = 73, MonCrabJet = 74, MonCrabDie = 75, BossSlam = 80, BossNova = 81, BossDie = 82` — เป็นข้อเสนอเท่านั้น แผนนี้ไม่เพิ่ม/enum แก้ `SfxId`; `WipeStarted` ยังซ้อนกับ `LobbyManager.GameOverShown(Wipe)` ได้; snapshot/ambient ชั้น 5 ใช้ `RunStarted`/`PlayerStateChanged` เดิม
  - `DungeonHud` เพิ่มข้อความ `"Down"` (สถานะ Body) และ `CombatHud` แยก canvas ใหม่ (`CombatCanvas`) — ไม่แตะ contract เสียง/`AudioSettingsStore` ของ Plan 6.5

## File Structure (Plan 7)

**สร้างใหม่ — runtime (`Assets/Scripts/Combat/`)**
- `CombatTypes.cs` — enums (`MonsterKind`, `MonsterSkillKind`, `MonsterAiState`, `MonsterPartKind`, `AttackResult`) + `CarriedMonsterPart` + `DungeonPartEntry` (wire structs)
- `CombatRules.cs` — static: ค่าผู้เล่น/อาวุธ/ระยะ/กรวย/cooldown/revive/carry/downed, `FormatHpLine`, `ResolveBodyPrompt`, `CarryHintText`, `DownedText`
- `MonsterRules.cs` — static: ตาราง part (ชื่อ/น้ำหนัก), สูตร scaling, `ChooseSkill`, `AttackTriggerRange`, `SkillHits`, `HorizontalDistance`, `HorizontalAngleDegrees`, `MonsterCountForRoom`, `MonsterKindForSpawn`, `MonsterPrefabNameFor`, `MonsterPrefabResourcePath`, `HitRadius`, `PatrolTarget`, `NextRandom`, `RollDropCount`, `ResolvePartPrompt`, `FormatMonsterHpLine`
- `MonsterDefinition.cs` — `ScriptableObject` (`[CreateAssetMenu(menuName = "ChromaDemo/Monster Definition")]`) + `Configure(...)`
- `MonsterDatabase.cs` — static catalog จาก `Resources/Monsters` เรียงตาม Id (`All`, `Count`, `Find(MonsterKind)`, `FindById`, `FindByIndex`, `IndexOf`, `Reload`)
- `MonsterAgent.cs` — `NetworkBehaviour` บน prefab มอน: NetworkVariables (`_hp`, `_maxHp`, `_level`, `_floor`, `_monsterId`, `_state`), `ConfigureServer`, `ServerTick`, `ServerApplyDamage`, AI (Patrol/Chase/Attack/Return/Dead), events
- `MonsterDirector.cs` — `NetworkBehaviour` บน prefab `DungeonManager`: spawn/despawn ตาม `DungeonRunView.GetMonsterSpawnPoints`, `TrySpawnForActiveRun`, `DespawnAll`, `ServerMeleeAttack`, `HandleMonsterDied`, events
- `PlayerCombat.cs` — `NetworkBehaviour` บน prefab `NetworkPlayer`: HP NetworkVariable, `ServerApplyDamage/ServerRevive/ServerResetHp`, owner-only input (LMB; วางร่าง = E ที่ DungeonInteractor), `TryAttack`, `RequestDropBody`, downed/carry owner state, events
- `DungeonBodyView.cs` — `MonoBehaviour` บนลูก `BodyPickup` ของ prefab ผู้เล่น: BoxCollider เปิดเฉพาะตอนเป็น Body ที่ยังไม่ถูกแบก + `ClientId` + `ConfigureOwner`
- `DungeonPartView.cs` — `MonoBehaviour` บน prefab `MonsterPartPickup`: `DropId/PartKind/Count/Configure`
- `CombatHud.cs` — `MonoBehaviour` uGUI สร้างด้วยโค้ด: `CombatCanvas/CombatPanel/{HpText,StateText}`, bind กับ `PlayerCombat`, ซ่อนเมื่อไม่ผูก

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `MonsterCatalogBuilder.cs` — สร้าง/อัปเดต `Assets/Resources/Monsters/*.asset` (4 ไฟล์) เมนู `ChromaDemo/Combat/Rebuild Monster Catalog`
- `MonsterPrefabBuilder.cs` — วัสดุ `Assets/Materials/Monsters/M_*.mat` (5 ไฟล์) + prefab มอน 4 ตัว (`Assets/Resources/Network/Monsters/Monster_*.prefab`) + `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab` เมนู `ChromaDemo/Combat/Rebuild Monster Prefabs`; `RefreshNetworkObjectHash` ต่อ prefab มอน

**สร้างใหม่ — generated by builders**
- `Assets/Resources/Monsters/{mana_slime,storm_bird,water_crab,royal_warden}.asset`
- `Assets/Materials/Monsters/{M_MonsterSlime,M_MonsterBird,M_MonsterCrab,M_MonsterBoss,M_MonsterPart}.mat`
- `Assets/Resources/Network/Monsters/{Monster_ManaSlime,Monster_StormBird,Monster_WaterCrab,Monster_RoyalWarden}.prefab`
- `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab`
- `Assets/Resources/Network/DungeonManager.prefab` (rebuild — เพิ่ม `MonsterDirector`)
- `Assets/Resources/Network/NetworkPlayer.prefab` (rebuild — เพิ่ม `PlayerCombat` + ลูก `BodyPickup` (`BoxCollider` + `DungeonBodyView`))
- `Assets/Scenes/Coop_Test.unity` (rebuild — เพิ่ม `CombatHud`, ลงทะเบียน prefab มอน 4 ตัว; **คง block เสียง + เศรษฐกิจ + ไอเทม + ดันเจี้ยน + lobby และของเดิมทุกบรรทัด**)

**แก้ไข — runtime**
- `Assets/Scripts/Dungeon/DungeonTypes.cs` — `DungeonPlayerStatus.Body = 4`; `DungeonPlayerEntry.CarrierClientId` + `NoCarrier` + ctor/serialize/equals; `DungeonActionResult` 22..28; `DungeonPromptKind` 7..9
- `Assets/Scripts/Dungeon/DungeonRules.cs` — `BodyStatusText`, `AltarAwakenedText`, `ReviveSpawnLocal/ReviveSpawnYaw/ReviveSpawnPosition`, `ResolveExitPrompt` 4-arg overload, `ResolveFinaleAltarPrompt` 3-arg overload, `FormatStatusLine(Body)`
- `Assets/Scripts/Dungeon/DungeonManager.cs` — `_parts`, `_bossDefeated`, `_syntheticParticipants`; events; `ServerMarkDead` → Body; `ServerPickupBody/ServerDropBody/ServerReviveCarriedBody/ServerPickupPart/ServerAddPartDrop/ServerMarkBossDefeated/ServerAddTestParticipant`; `ServerDescend/ServerAscend` พาร่างไปด้วย; `ServerExtract` เช็ค CarryingBody; `UpdateServer` sweep (synthetic skip, release/abandon); `TryFinishRun` rewrite + `HandleWipe` + `MarkBodyAbandoned` + `AbandonBodies`; `Request*` + ServerRpc ใหม่ 4 ตัว; reset combat HP ใน `ServerStartRun`
- `Assets/Scripts/Dungeon/DungeonInteractor.cs` — raycast เพิ่ม `DungeonPartView`/`DungeonBodyView`, exit prompt ใช้ overload 4-arg (Revive), `TryInteract` cases `Part`/`Body`/`Revive`, altar ใช้ `BossDefeated`
- `Assets/Scripts/Dungeon/DungeonRunView.cs` — `_partViews`, `PartViewCount`, `TryGetPartView`, `SyncPartViews`, `SyncPartVisibility`, `Clear` ล้าง part views
- `Assets/Scripts/Items/PlayerInventory.cs` — `_parts` (`NetworkList<CarriedMonsterPart>`), `MonsterPartCount`, `PartStackCount`, `MonsterPartsWeight`, `GetPartKind/GetPartCount/CountOfPart`, `ServerAddMonsterPart/ServerClearMonsterParts/ServerDropAllCarried/ServerDrainMana`, `Weight` บวก `MonsterPartsWeight`, `ResetToStartingState` เคลียร์ `_parts`
- `Assets/Scripts/Economy/EconomyTypes.cs` — `GameOverReason.Wipe = 3`
- `Assets/Scripts/Economy/EconomyRules.cs` — `GameOverMessage(Wipe)`
- `Assets/Scripts/Economy/EconomyManager.cs` — `ServerTriggerWipe()`
- `Assets/Scripts/Lobby/LobbyRules.cs` — `FormatGameOverTitle(Wipe)`
- `Assets/Scripts/Lobby/LobbyManager.cs` — `ServerStartRound` loop เพิ่ม `PlayerCombat.ServerResetHp()` (null-safe)
- `Assets/Scripts/Player/FirstPersonController.cs` — เพิ่ม `public float SpeedMultiplier { get; set; } = 1f;` (clamp 0.1..2) และคูณ `targetSpeed`

**แก้ไข — editor**
- `Assets/Editor/NetworkPlayerPrefabBuilder.cs` — แทรกต่อท้าย block `DungeonInteractor` (ก่อน `camGo.SetActive(false);`) เพิ่ม `PlayerCombat` (ผูก `playerCamera`) + ลูก `BodyPickup` (`BoxCollider` + `DungeonBodyView` ผูก `ownerNetworkObject`) — บรรทัดเดิมทุกบรรทัดคงไว้
- `Assets/Editor/DungeonManagerPrefabBuilder.cs` — เพิ่ม `root.AddComponent<MonsterDirector>();` หลัง `DungeonManager` (property `seedOverride` เดิมคงไว้)
- `Assets/Editor/CoopTestSceneBuilder.cs` — แทรก block Plan 7 ต่อท้าย block lobby (หลัง `lobbyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน `EditorSceneManager.MarkSceneDirty(scene);`) — บรรทัดเดิมทุกบรรทัดคงไว้

**Tests (`Assets/Tests/PlayMode/` — ไฟล์ใหม่ทั้งหมด ไม่แตะไฟล์เดิม ยกเว้นที่ระบุ)**
- Task 1: `CombatRulesTests.cs` (6 methods), `MonsterRulesTests.cs` (6 methods) — C# ล้วน ไม่มีพอร์ต
- Task 2: `PlayerInventoryCombatTests.cs` (5 methods) — พอร์ต 47941
- Task 3: `DungeonBodyReviveTests.cs` (7 methods) — พอร์ต 47942; `DungeonWipeTests.cs` (4 methods) — พอร์ต 47943; **แก้** `DungeonManagerHostTests.cs` (rewrite 1 method เดิม)
- Task 4: `PlayerCombatTests.cs` (4 methods) — พอร์ต 47944
- Task 5: `MonsterDirectorTests.cs` (6 methods) — พอร์ต 47945
- Task 6: `CombatHudTests.cs` (4 methods) — พอร์ต 47946; `CombatInteractorTests.cs` (3 methods) — พอร์ต 47947; `CombatRunViewTests.cs` (2 methods) — พอร์ต 47948
- Task 7: `CombatSceneTests.cs` (3 methods) — พอร์ต 47949
- รวม **50 methods ใหม่**

---

### Task 1: กติกา/ชนิด/ข้อมูลมอน — `CombatTypes` + `CombatRules` + `MonsterRules` + `MonsterDefinition` + `MonsterDatabase` + ต่อยอด `DungeonTypes`/`DungeonRules` + `MonsterCatalogBuilder` (C# ล้วน + SO assets)

**Files:**
- Create: `Assets/Scripts/Combat/CombatTypes.cs`, `Assets/Scripts/Combat/CombatRules.cs`, `Assets/Scripts/Combat/MonsterRules.cs`, `Assets/Scripts/Combat/MonsterDefinition.cs`, `Assets/Scripts/Combat/MonsterDatabase.cs`, `Assets/Editor/MonsterCatalogBuilder.cs`
- Modify: `Assets/Scripts/Dungeon/DungeonTypes.cs`, `Assets/Scripts/Dungeon/DungeonRules.cs`
- Generated: `Assets/Resources/Monsters/{mana_slime,storm_bird,water_crab,royal_warden}.asset`
- Test: `Assets/Tests/PlayMode/CombatRulesTests.cs`, `Assets/Tests/PlayMode/MonsterRulesTests.cs`

**Interfaces:**
- Consumes: `DungeonTypes.cs` (`DungeonPlayerStatus`, `DungeonPlayerEntry`, `DungeonActionResult`, `DungeonPromptKind`, `DungeonPrompt`, `DungeonRoomKind`), `DungeonRules.cs`, `ItemRules.WeightEpsilon`
- Produces (ทุกอย่างใน Global Constraints "ชนิด/ค่า/สูตร/ข้อความที่ pin"):
  - `CombatTypes.cs`: `MonsterKind`, `MonsterSkillKind`, `MonsterAiState`, `MonsterPartKind`, `AttackResult`, `CarriedMonsterPart`, `DungeonPartEntry`
  - `CombatRules`: constants + `FormatHpLine(float,float) -> string`, `ResolveBodyPrompt(bool inDungeon, int localFloor, int bodyFloor, bool bodyExists, bool bodyIsBody, int bodyPlayerNumber, bool carrierAlreadyCarrying) -> DungeonPrompt`, `CarryHintText(int) -> string`, `DownedText`
  - `MonsterRules`: constants + `PartDisplayName(MonsterPartKind) -> string`, `PartWeight(MonsterPartKind) -> float`, `MaxHp(MonsterDefinition, int) -> float`, `Damage(MonsterDefinition, int) -> float`, `SkillDamageMultiplier(MonsterSkillKind) -> float`, `SkillDamage(MonsterDefinition, int, MonsterSkillKind) -> float`, `LightHitsToKill(MonsterDefinition, int) -> int`, `ChooseSkill(MonsterDefinition, float) -> MonsterSkillKind`, `AttackTriggerRange(MonsterDefinition) -> float`, `SkillHits(MonsterSkillKind, Vector3 monsterPos, Vector3 monsterForward, Vector3 targetPos, MonsterDefinition) -> bool`, `HorizontalDistance(Vector3, Vector3) -> float`, `HorizontalAngleDegrees(Vector3 forward, Vector3 direction) -> float`, `MonsterCountForRoom(DungeonRoomKind) -> int`, `MonsterKindForSpawn(int floor, int slot) -> MonsterKind`, `MonsterPrefabNameFor(MonsterKind) -> string`, `MonsterPrefabResourcePath(MonsterKind) -> string`, `HitRadius(MonsterKind) -> float`, `PatrolTarget(MonsterKind, Vector3 spawn, Vector3 roomCenter) -> Vector3`, `NextRandom(ref uint) -> uint`, `RollDropCount(MonsterDefinition, int runSeed, int monsterId) -> int`, `ResolvePartPrompt(bool taken, bool inDungeon, int partFloor, int playerFloor, MonsterPartKind kind, int count, float weight, float capacity) -> DungeonPrompt`, `FormatMonsterHpLine(string displayName, int level, float hp, float maxHp) -> string`
  - `MonsterDefinition` (SO): properties `Id, DisplayName, Description, Kind, Skill, BaseHp, HpPerLevel, BaseDamage, DamagePerLevel, MoveSpeed, AttackRange, AttackIntervalSeconds, WindupSeconds, AggroRange, LeashRange, DropPart, DropMin, DropMax, DropChance`; `Configure(string id, string displayName, string description, MonsterKind kind, MonsterSkillKind skill, float baseHp, float hpPerLevel, float baseDamage, float damagePerLevel, float moveSpeed, float attackRange, float attackInterval, float windup, float aggroRange, float leashRange, MonsterPartKind dropPart, int dropMin, int dropMax, float dropChance)` (clamp ค่าติดลบเป็น 0, dropMin/dropMax ≥ 0, dropChance clamp01)
  - `MonsterDatabase`: `ResourcesFolder = "Monsters"`, `All`, `Count`, `Find(MonsterKind kind)`, `FindById(string id)`, `FindByIndex(int index)`, `IndexOf(string id)`, `Reload()`
  - `DungeonTypes`: `DungeonPlayerStatus.Body = 4`; `DungeonPlayerEntry.CarrierClientId`, `DungeonPlayerEntry.NoCarrier`, ctor 4-arg (default `NoCarrier`); `DungeonActionResult` 22..28; `DungeonPromptKind` 7..9
  - `DungeonRules`: `BodyStatusText`, `AltarAwakenedText`, `ReviveSpawnLocal`, `ReviveSpawnYaw`, `ReviveSpawnPosition(DungeonFloorLayout) -> Vector3`, `ResolveExitPrompt(bool, int, bool carryingBody, int carriedPlayerNumber) -> DungeonPrompt`, `ResolveFinaleAltarPrompt(bool, int, bool bossDefeated) -> DungeonPrompt`, `FormatStatusLine(Body)` → `"Down"`
  - `ChromaDemo.EditorTools.MonsterCatalogBuilder`: `MonstersDir = "Assets/Resources/Monsters"`, `[MenuItem("ChromaDemo/Combat/Rebuild Monster Catalog")] RebuildFromMenu()`, `public static MonsterDefinition[] Build()` (upsert 4 assets ตามตาราง, `EditorUtility.SetDirty`, `AssetDatabase.SaveAssets/Refresh`, `MonsterDatabase.Reload()`, log `[MonsterCatalogBuilder] Built Assets/Resources/Monsters`)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CombatRulesTests.cs`**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class CombatRulesTests
    {
        [Test]
        public void PlayerHpAndMelee_Constants_ArePinned()
        {
            Assert.AreEqual(100f, CombatRules.MaxHp);
            Assert.AreEqual(100f, CombatRules.StartingHp);
            Assert.AreEqual(6f, CombatRules.MeleeDamage);
            Assert.AreEqual(2.6f, CombatRules.MeleeRange);
            Assert.AreEqual(70f, CombatRules.MeleeConeDegrees);
            Assert.AreEqual(0.45f, CombatRules.AttackCooldownSeconds);
            Assert.AreEqual(50f, CombatRules.ReviveHp);
            Assert.AreEqual(0.65f, CombatRules.CarrySpeedMultiplier);
            Assert.AreEqual(10f, CombatRules.ManaSlimeManaDrain);
            Assert.AreEqual(0.9f, CombatRules.BodyFollowDistance);
            Assert.AreEqual(10f, CombatRules.TargetLookRange);
            Assert.AreEqual(25f, CombatRules.TargetLookConeDegrees);
            Assert.AreEqual("You are down - a teammate must carry you to the Floor 1 exit", CombatRules.DownedText);
            Assert.AreEqual("HP: 100/100", CombatRules.FormatHpLine(100f, 100f));
            Assert.AreEqual("HP: 0/100", CombatRules.FormatHpLine(-3f, 100f));
            Assert.AreEqual("HP: 50/100", CombatRules.FormatHpLine(49.2f, 100f));
        }

        [Test]
        public void ResolveExitPrompt_CarryingBody_OnFloor1_UsesRevivePrompt()
        {
            Assert.IsFalse(DungeonRules.ResolveExitPrompt(false, 1, true, 2).HasTarget);
            DungeonPrompt revive = DungeonRules.ResolveExitPrompt(true, 1, true, 2);
            Assert.IsTrue(revive.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Revive, revive.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, revive.Status);
            Assert.AreEqual("Revive Player 2 at the shrine: [E]", revive.Text);

            DungeonPrompt wrongFloor = DungeonRules.ResolveExitPrompt(true, 2, true, 2);
            Assert.AreEqual(DungeonPromptKind.Exit, wrongFloor.Kind);
            Assert.AreEqual(DungeonActionResult.NotOnFloor, wrongFloor.Status);
            Assert.AreEqual("Exit: Only on Floor 1", wrongFloor.Text);

            DungeonPrompt normal = DungeonRules.ResolveExitPrompt(true, 1, false, 0);
            Assert.AreEqual(DungeonPromptKind.Exit, normal.Kind);
            Assert.AreEqual("Exit to home: [E] Extract", normal.Text);

            Assert.AreEqual("Exit to home: [E] Extract", DungeonRules.ResolveExitPrompt(true, 1, true, 0).Text, "Body number 0 falls back to extract.");
            Assert.AreEqual("Revive Player 3 at the shrine: [E]", DungeonRules.ResolveExitPrompt(true, 1, true, 3).Text);
        }

        [Test]
        public void ResolveBodyPrompt_RulesAndTexts()
        {
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(false, 1, 1, true, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 2, 1, true, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, true, false, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, false, true, 2, false).HasTarget);
            Assert.IsFalse(CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 0, false).HasTarget);

            DungeonPrompt carry = CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 2, false);
            Assert.IsTrue(carry.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Body, carry.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, carry.Status);
            Assert.AreEqual("Carry Player 2's body: [E]", carry.Text);

            DungeonPrompt busy = CombatRules.ResolveBodyPrompt(true, 1, 1, true, true, 2, true);
            Assert.IsTrue(busy.HasTarget);
            Assert.IsFalse(busy.IsActionable);
            Assert.AreEqual(DungeonActionResult.AlreadyCarrying, busy.Status);
            Assert.AreEqual("Already carrying a body", busy.Text);

            Assert.AreEqual("Carrying Player 2's body - [E] Drop", CombatRules.CarryHintText(2));
            Assert.AreEqual("Carrying Player 1's body - [E] Drop", CombatRules.CarryHintText(1));
        }

        [Test]
        public void DungeonRules_BodyStatus_ReviveSpawn_AltarAwakened()
        {
            Assert.AreEqual(DungeonPlayerStatus.Body, (DungeonPlayerStatus)4);
            Assert.AreEqual("Down", DungeonRules.BodyStatusText);
            Assert.AreEqual("Down", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Body));
            Assert.AreEqual("Floor: -", DungeonRules.FormatFloorLine(DungeonPlayerStatus.Body, 1));
            Assert.AreEqual("In dungeon", DungeonRules.FormatStatusLine(DungeonPlayerStatus.InDungeon));
            Assert.AreEqual("Dead", DungeonRules.FormatStatusLine(DungeonPlayerStatus.Dead));

            Assert.AreEqual(new Vector3(3.5f, 0.05f, 3.2f), DungeonRules.ReviveSpawnLocal);
            Assert.AreEqual(0f, DungeonRules.ReviveSpawnYaw);
            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(DungeonRules.SeedForDay(1), 1);
            DungeonCell entrance = floor1.GetCell(floor1.StartCellIndex);
            Vector3 expected = DungeonRules.CellCenter(1, entrance.X, entrance.Y) + new Vector3(3.5f, 0.05f, 3.2f);
            Vector3 actual = DungeonRules.ReviveSpawnPosition(floor1);
            Assert.AreEqual(expected.x, actual.x, 0.0001f);
            Assert.AreEqual(expected.y, actual.y, 0.0001f);
            Assert.AreEqual(expected.z, actual.z, 0.0001f);

            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(false, 5, true).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(true, 4, true).HasTarget);
            DungeonPrompt sealedPrompt = DungeonRules.ResolveFinaleAltarPrompt(true, 5);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.AreEqual(sealedPrompt.Text, DungeonRules.ResolveFinaleAltarPrompt(true, 5, false).Text);
            Assert.IsFalse(sealedPrompt.IsActionable);

            DungeonPrompt awake = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, awake.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, awake.Status);
            Assert.AreEqual("The royal altar hums, waiting for the royal blade.", awake.Text);
            Assert.AreEqual(DungeonRules.AltarAwakenedText, awake.Text);
            Assert.IsFalse(awake.IsActionable, "The royal blade ending belongs to Plan 8.");
        }

        [Test]
        public void MonsterPartPrompts_UseWeightAndCapacity()
        {
            Assert.AreEqual(0.5f, MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(0.25f, MonsterRules.PartWeight(MonsterPartKind.StormFeather));
            Assert.AreEqual(0.8f, MonsterRules.PartWeight(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(1.5f, MonsterRules.PartWeight(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(0f, MonsterRules.PartWeight(MonsterPartKind.None));
            Assert.AreEqual("Mana Slime Gel", MonsterRules.PartDisplayName(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual("Storm Feather", MonsterRules.PartDisplayName(MonsterPartKind.StormFeather));
            Assert.AreEqual("Water Crab Shell", MonsterRules.PartDisplayName(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual("Warden Crown Shard", MonsterRules.PartDisplayName(MonsterPartKind.WardenCrownShard));

            Assert.IsFalse(MonsterRules.ResolvePartPrompt(true, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, false, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, true, 2, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f).HasTarget);
            Assert.IsFalse(MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.None, 2, 1f, 10f).HasTarget);

            DungeonPrompt take = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 1f, 10f);
            Assert.IsTrue(take.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Part, take.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, take.Status);
            Assert.AreEqual("Take Mana Slime Gel x2 (1.0 kg): [E]", take.Text);

            DungeonPrompt heavy = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.ManaSlimeGel, 2, 9.5f, 10f);
            Assert.IsFalse(heavy.IsActionable);
            Assert.AreEqual(DungeonActionResult.TooHeavy, heavy.Status);
            Assert.AreEqual("Monster part: Too heavy (carry 10.5/10.0)", heavy.Text);

            DungeonPrompt exact = MonsterRules.ResolvePartPrompt(false, true, 1, 1, MonsterPartKind.WardenCrownShard, 6, 1f, 10f);
            Assert.IsTrue(exact.IsActionable, "1.0 + 9.0 == capacity 10.0 fits.");
            Assert.AreEqual("Take Warden Crown Shard x6 (9.0 kg): [E]", exact.Text);
        }

        [Test]
        public void DungeonTypes_NewWireValues_AreAppended()
        {
            Assert.AreEqual(4, (int)DungeonPlayerStatus.Body);
            Assert.AreEqual(22, (int)DungeonActionResult.InvalidBody);
            Assert.AreEqual(23, (int)DungeonActionResult.BodyTaken);
            Assert.AreEqual(24, (int)DungeonActionResult.AlreadyCarrying);
            Assert.AreEqual(25, (int)DungeonActionResult.NotCarrying);
            Assert.AreEqual(26, (int)DungeonActionResult.CarryingBody);
            Assert.AreEqual(27, (int)DungeonActionResult.InvalidPart);
            Assert.AreEqual(28, (int)DungeonActionResult.PartTaken);
            Assert.AreEqual(7, (int)DungeonPromptKind.Body);
            Assert.AreEqual(8, (int)DungeonPromptKind.Part);
            Assert.AreEqual(9, (int)DungeonPromptKind.Revive);

            var three = new DungeonPlayerEntry(0UL, 2, DungeonPlayerStatus.Dead);
            Assert.AreEqual(ulong.MaxValue, DungeonPlayerEntry.NoCarrier);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, three.CarrierClientId);
            var carried = new DungeonPlayerEntry(5UL, 1, DungeonPlayerStatus.Body, 3UL);
            Assert.AreEqual(3UL, carried.CarrierClientId);
            Assert.AreNotEqual(carried, three);
            Assert.AreEqual(new DungeonPlayerEntry(0UL, 2, DungeonPlayerStatus.Dead), three);

            Assert.IsFalse(DungeonRules.IsOut(DungeonPlayerStatus.Body));
            Assert.IsTrue(DungeonRules.IsOut(DungeonPlayerStatus.Dead));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Body) }));
            Assert.IsFalse(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Body), new DungeonPlayerEntry(1, 1, DungeonPlayerStatus.Extracted) }));
            Assert.IsTrue(DungeonRules.AllPlayersOut(new[] { new DungeonPlayerEntry(0, 1, DungeonPlayerStatus.Dead), new DungeonPlayerEntry(1, 1, DungeonPlayerStatus.Extracted) }));

            var part = new CarriedMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, part.PartKind);
            Assert.AreEqual((ushort)2, part.Count);
            Assert.AreEqual(new CarriedMonsterPart(MonsterPartKind.ManaSlimeGel, 2), part);

            var drop = new DungeonPartEntry(3, MonsterPartKind.StormFeather, 2, 1, new Vector3(1f, 2f, 3f));
            Assert.AreEqual((ushort)3, drop.DropId);
            Assert.AreEqual(MonsterPartKind.StormFeather, drop.PartKind);
            Assert.AreEqual((byte)2, drop.Floor);
            Assert.AreEqual((ushort)1, drop.Count);
            Assert.IsFalse(drop.Taken);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), drop.Position);
            Assert.AreEqual(new DungeonPartEntry(3, MonsterPartKind.StormFeather, 2, 1, new Vector3(1f, 2f, 3f)), drop);
        }
    }
}
```

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `MonsterRulesTests.cs`**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class MonsterRulesTests
    {
        private static MonsterDefinition Def(MonsterKind kind)
        {
            MonsterDefinition def = MonsterDatabase.Find(kind);
            Assert.IsNotNull(def, "Missing MonsterDefinition for " + kind + " in Resources/Monsters.");
            return def;
        }

        [Test]
        public void Catalog_Definitions_MatchPinnedStats()
        {
            MonsterDatabase.Reload();
            Assert.AreEqual(4, MonsterDatabase.Count);
            Assert.AreEqual(0, MonsterDatabase.IndexOf("mana_slime"));
            Assert.AreEqual(1, MonsterDatabase.IndexOf("royal_warden"));
            Assert.AreEqual(2, MonsterDatabase.IndexOf("storm_bird"));
            Assert.AreEqual(3, MonsterDatabase.IndexOf("water_crab"));
            Assert.AreSame(MonsterDatabase.Find(MonsterKind.ManaSlime), MonsterDatabase.FindById("mana_slime"));
            Assert.AreEqual("Mana Slime Gel", MonsterRules.PartDisplayName(MonsterDatabase.Find(MonsterKind.ManaSlime).DropPart));

            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            Assert.AreEqual("mana_slime", slime.Id);
            Assert.AreEqual("Mana Slime", slime.DisplayName);
            Assert.AreEqual(MonsterKind.ManaSlime, slime.Kind);
            Assert.AreEqual(MonsterSkillKind.ManaBite, slime.Skill);
            Assert.AreEqual(10f, slime.BaseHp, 0.001f);
            Assert.AreEqual(2f, slime.HpPerLevel, 0.001f);
            Assert.AreEqual(6f, slime.BaseDamage, 0.001f);
            Assert.AreEqual(1f, slime.DamagePerLevel, 0.001f);
            Assert.AreEqual(1.8f, slime.MoveSpeed, 0.001f);
            Assert.AreEqual(1.8f, slime.AttackRange, 0.001f);
            Assert.AreEqual(1.4f, slime.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.25f, slime.WindupSeconds, 0.001f);
            Assert.AreEqual(6f, slime.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, slime.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, slime.DropPart);
            Assert.AreEqual(1, slime.DropMin);
            Assert.AreEqual(2, slime.DropMax);
            Assert.AreEqual(1f, slime.DropChance, 0.001f);

            MonsterDefinition bird = Def(MonsterKind.StormBird);
            Assert.AreEqual("storm_bird", bird.Id);
            Assert.AreEqual("Storm Bird", bird.DisplayName);
            Assert.AreEqual(MonsterSkillKind.GustBolt, bird.Skill);
            Assert.AreEqual(8f, bird.BaseHp, 0.001f);
            Assert.AreEqual(2f, bird.HpPerLevel, 0.001f);
            Assert.AreEqual(5f, bird.BaseDamage, 0.001f);
            Assert.AreEqual(1f, bird.DamagePerLevel, 0.001f);
            Assert.AreEqual(3.6f, bird.MoveSpeed, 0.001f);
            Assert.AreEqual(7f, bird.AttackRange, 0.001f);
            Assert.AreEqual(2f, bird.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.45f, bird.WindupSeconds, 0.001f);
            Assert.AreEqual(6.5f, bird.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, bird.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.StormFeather, bird.DropPart);
            Assert.AreEqual(1, bird.DropMin);
            Assert.AreEqual(1, bird.DropMax);
            Assert.AreEqual(0.75f, bird.DropChance, 0.001f);

            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            Assert.AreEqual("water_crab", crab.Id);
            Assert.AreEqual("Water Crab", crab.DisplayName);
            Assert.AreEqual(MonsterSkillKind.WaterJet, crab.Skill);
            Assert.AreEqual(14f, crab.BaseHp, 0.001f);
            Assert.AreEqual(3f, crab.HpPerLevel, 0.001f);
            Assert.AreEqual(7f, crab.BaseDamage, 0.001f);
            Assert.AreEqual(1f, crab.DamagePerLevel, 0.001f);
            Assert.AreEqual(1.6f, crab.MoveSpeed, 0.001f);
            Assert.AreEqual(5f, crab.AttackRange, 0.001f);
            Assert.AreEqual(2.4f, crab.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.6f, crab.WindupSeconds, 0.001f);
            Assert.AreEqual(6f, crab.AggroRange, 0.001f);
            Assert.AreEqual(5.5f, crab.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, crab.DropPart);
            Assert.AreEqual(1, crab.DropMin);
            Assert.AreEqual(2, crab.DropMax);
            Assert.AreEqual(0.75f, crab.DropChance, 0.001f);

            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);
            Assert.AreEqual("royal_warden", boss.Id);
            Assert.AreEqual("Royal Warden", boss.DisplayName);
            Assert.AreEqual(MonsterKind.RoyalWarden, boss.Kind);
            Assert.AreEqual(MonsterSkillKind.RoyalSlam, boss.Skill);
            Assert.AreEqual(120f, boss.BaseHp, 0.001f);
            Assert.AreEqual(0f, boss.HpPerLevel, 0.001f);
            Assert.AreEqual(10f, boss.BaseDamage, 0.001f);
            Assert.AreEqual(1f, boss.DamagePerLevel, 0.001f);
            Assert.AreEqual(2.2f, boss.MoveSpeed, 0.001f);
            Assert.AreEqual(2.8f, boss.AttackRange, 0.001f);
            Assert.AreEqual(2.2f, boss.AttackIntervalSeconds, 0.001f);
            Assert.AreEqual(0.5f, boss.WindupSeconds, 0.001f);
            Assert.AreEqual(8f, boss.AggroRange, 0.001f);
            Assert.AreEqual(6.5f, boss.LeashRange, 0.001f);
            Assert.AreEqual(MonsterPartKind.WardenCrownShard, boss.DropPart);
            Assert.AreEqual(1, boss.DropMin);
            Assert.AreEqual(2, boss.DropMax);
            Assert.AreEqual(1f, boss.DropChance, 0.001f);
            Assert.AreEqual(4, MonsterRules.MaxLevel);
            Assert.AreEqual(4, System.Enum.GetValues(typeof(MonsterKind)).Length - 1);
        }

        [Test]
        public void Scaling_ByFloorLevel_MatchesPinnedStats()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            Assert.AreEqual(12f, MonsterRules.MaxHp(slime, 2), 0.001f);
            Assert.AreEqual(16f, MonsterRules.MaxHp(slime, 4), 0.001f);
            Assert.AreEqual(20f, MonsterRules.MaxHp(slime, 6), 0.001f);
            Assert.AreEqual(24f, MonsterRules.MaxHp(slime, 8), 0.001f);
            Assert.AreEqual(28f, MonsterRules.MaxHp(slime, 10), 0.001f);
            Assert.AreEqual(MonsterRules.MaxHp(slime, 1), MonsterRules.MaxHp(slime, 0), 0.001f, "Level clamps to 1.");
            Assert.AreEqual(MonsterRules.MaxHp(slime, 10), MonsterRules.MaxHp(slime, 99), 0.001f, "Level clamps to 10.");
            Assert.AreEqual(7f, MonsterRules.Damage(slime, 2), 0.001f);
            Assert.AreEqual(9f, MonsterRules.Damage(slime, 4), 0.001f);
            Assert.AreEqual(11f, MonsterRules.Damage(slime, 6), 0.001f);
            Assert.AreEqual(13f, MonsterRules.Damage(slime, 8), 0.001f);

            MonsterDefinition bird = Def(MonsterKind.StormBird);
            Assert.AreEqual(18f, MonsterRules.MaxHp(bird, 6), 0.001f);
            Assert.AreEqual(22f, MonsterRules.MaxHp(bird, 8), 0.001f);
            Assert.AreEqual(10f, MonsterRules.Damage(bird, 6), 0.001f);
            Assert.AreEqual(12f, MonsterRules.Damage(bird, 8), 0.001f);

            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            Assert.AreEqual(35f, MonsterRules.MaxHp(crab, 8), 0.001f);
            Assert.AreEqual(14f, MonsterRules.Damage(crab, 8), 0.001f);

            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);
            Assert.AreEqual(120f, MonsterRules.MaxHp(boss, 10), 0.001f);
            Assert.AreEqual(19f, MonsterRules.Damage(boss, 10), 0.001f);
            Assert.AreEqual(1f, MonsterRules.SkillDamageMultiplier(MonsterSkillKind.RoyalSlam), 0.001f);
            Assert.AreEqual(1.5f, MonsterRules.SkillDamageMultiplier(MonsterSkillKind.BloodNova), 0.001f);
            Assert.AreEqual(28.5f, MonsterRules.SkillDamage(boss, 10, MonsterSkillKind.BloodNova), 0.001f);
            Assert.AreEqual(19f, MonsterRules.SkillDamage(boss, 10, MonsterSkillKind.RoyalSlam), 0.001f);

            Assert.AreEqual(2, MonsterRules.LightHitsToKill(slime, 2));
            Assert.AreEqual(3, MonsterRules.LightHitsToKill(slime, 4));
            Assert.AreEqual(3, MonsterRules.LightHitsToKill(bird, 6));
            Assert.AreEqual(4, MonsterRules.LightHitsToKill(bird, 8));
            Assert.AreEqual(6, MonsterRules.LightHitsToKill(crab, 8));
            Assert.AreEqual(20, MonsterRules.LightHitsToKill(boss, 10));
            Assert.AreEqual(0f, MonsterRules.MaxHp(null, 5));
            Assert.AreEqual(0, MonsterRules.LightHitsToKill(null, 5));
        }

        [Test]
        public void SpawnDistribution_KindsAndCounts()
        {
            Assert.AreEqual(2, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Combat));
            Assert.AreEqual(1, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Finale));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Entrance));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Start));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Treasure));
            Assert.AreEqual(0, MonsterRules.MonsterCountForRoom(DungeonRoomKind.Stairs));

            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(1, 0));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(1, 1));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(2, 1));
            Assert.AreEqual(MonsterKind.ManaSlime, MonsterRules.MonsterKindForSpawn(3, 0));
            Assert.AreEqual(MonsterKind.StormBird, MonsterRules.MonsterKindForSpawn(3, 1));
            Assert.AreEqual(MonsterKind.StormBird, MonsterRules.MonsterKindForSpawn(4, 0));
            Assert.AreEqual(MonsterKind.WaterCrab, MonsterRules.MonsterKindForSpawn(4, 1));
            Assert.AreEqual(MonsterKind.RoyalWarden, MonsterRules.MonsterKindForSpawn(5, 0));

            Assert.AreEqual("Monster_ManaSlime", MonsterRules.MonsterPrefabNameFor(MonsterKind.ManaSlime));
            Assert.AreEqual("Monster_StormBird", MonsterRules.MonsterPrefabNameFor(MonsterKind.StormBird));
            Assert.AreEqual("Monster_WaterCrab", MonsterRules.MonsterPrefabNameFor(MonsterKind.WaterCrab));
            Assert.AreEqual("Monster_RoyalWarden", MonsterRules.MonsterPrefabNameFor(MonsterKind.RoyalWarden));
            Assert.AreEqual("Network/Monsters/Monster_ManaSlime", MonsterRules.MonsterPrefabResourcePath(MonsterKind.ManaSlime));
            Assert.AreEqual("Network/Monsters/Monster_RoyalWarden", MonsterRules.MonsterPrefabResourcePath(MonsterKind.RoyalWarden));
            Assert.AreEqual("Dungeon/Rooms/MonsterPartPickup", MonsterRules.PartPickupPrefabPath);

            Assert.AreEqual(0.5f, MonsterRules.HitRadius(MonsterKind.ManaSlime), 0.001f);
            Assert.AreEqual(0.5f, MonsterRules.HitRadius(MonsterKind.StormBird), 0.001f);
            Assert.AreEqual(0.7f, MonsterRules.HitRadius(MonsterKind.WaterCrab), 0.001f);
            Assert.AreEqual(1.2f, MonsterRules.HitRadius(MonsterKind.RoyalWarden), 0.001f);
            Assert.AreEqual(0f, MonsterRules.HitRadius(MonsterKind.None), 0.001f);

            Vector3 patrol = MonsterRules.PatrolTarget(MonsterKind.ManaSlime, new Vector3(-2f, 0f, 2f), Vector3.zero);
            Assert.AreEqual(-1f, patrol.x, 0.001f);
            Assert.AreEqual(0f, patrol.y, 0.001f);
            Assert.AreEqual(1f, patrol.z, 0.001f);
            Vector3 bossPatrol = MonsterRules.PatrolTarget(MonsterKind.RoyalWarden, new Vector3(-2f, 0f, 2f), Vector3.zero);
            Assert.AreEqual(-1.3f, bossPatrol.x, 0.001f);
            Assert.AreEqual(1.3f, bossPatrol.z, 0.001f);
        }

        [Test]
        public void SkillSelection_And_HitChecks()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            MonsterDefinition bird = Def(MonsterKind.StormBird);
            MonsterDefinition crab = Def(MonsterKind.WaterCrab);
            MonsterDefinition boss = Def(MonsterKind.RoyalWarden);

            Assert.AreEqual(1.8f, MonsterRules.AttackTriggerRange(slime), 0.001f);
            Assert.AreEqual(7f, MonsterRules.AttackTriggerRange(bird), 0.001f);
            Assert.AreEqual(5f, MonsterRules.AttackTriggerRange(crab), 0.001f);
            Assert.AreEqual(5.5f, MonsterRules.AttackTriggerRange(boss), 0.001f);
            Assert.AreEqual(0f, MonsterRules.AttackTriggerRange(null), 0.001f);

            Assert.AreEqual(MonsterSkillKind.ManaBite, MonsterRules.ChooseSkill(slime, 1.8f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(slime, 1.81f));
            Assert.AreEqual(MonsterSkillKind.GustBolt, MonsterRules.ChooseSkill(bird, 7f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(bird, 7.01f));
            Assert.AreEqual(MonsterSkillKind.WaterJet, MonsterRules.ChooseSkill(crab, 5f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(crab, 5.01f));
            Assert.AreEqual(MonsterSkillKind.RoyalSlam, MonsterRules.ChooseSkill(boss, 2.8f));
            Assert.AreEqual(MonsterSkillKind.BloodNova, MonsterRules.ChooseSkill(boss, 2.81f));
            Assert.AreEqual(MonsterSkillKind.BloodNova, MonsterRules.ChooseSkill(boss, 5.5f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(boss, 5.51f));
            Assert.AreEqual(MonsterSkillKind.None, MonsterRules.ChooseSkill(null, 1f));


            Vector3 pos = new Vector3(10f, 0f, 0f);
            Vector3 fwd = Vector3.forward;
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos + new Vector3(0f, 0f, 1.8f), slime));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos + new Vector3(0f, 0f, 1.81f), slime));
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.GustBolt, pos, fwd, pos + new Vector3(5f, 0f, 4f), bird));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.GustBolt, pos, fwd, pos + new Vector3(5f, 0f, 4.1f), bird));

            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(1f, 0f, 4f), crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(0f, 0f, -2f), crab), "Behind the crab misses.");
            float angle20 = 20f * Mathf.Deg2Rad;
            float angle40 = 40f * Mathf.Deg2Rad;
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(Mathf.Sin(angle20), 0f, Mathf.Cos(angle20)) * 3f, crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(Mathf.Sin(angle40), 0f, Mathf.Cos(angle40)) * 3f, crab));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.WaterJet, pos, fwd, pos + new Vector3(0f, 0f, 5.01f), crab));

            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.RoyalSlam, pos, fwd, pos + new Vector3(0f, 0f, 2.8f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.RoyalSlam, pos, fwd, pos + new Vector3(0f, 0f, 2.81f), boss));
            Assert.IsTrue(MonsterRules.SkillHits(MonsterSkillKind.BloodNova, pos, fwd, pos + new Vector3(0f, 0f, -5.5f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.BloodNova, pos, fwd, pos + new Vector3(0f, 0f, -5.51f), boss));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.None, pos, fwd, pos, slime));
            Assert.IsFalse(MonsterRules.SkillHits(MonsterSkillKind.ManaBite, pos, fwd, pos, null));

            Assert.AreEqual(5f, MonsterRules.HorizontalDistance(new Vector3(1f, 0f, 1f), new Vector3(4f, 9f, 5f)), 0.001f);
            Assert.AreEqual(0f, MonsterRules.HorizontalAngleDegrees(Vector3.zero, Vector3.forward), 0.001f);
            Assert.AreEqual(90f, MonsterRules.HorizontalAngleDegrees(Vector3.forward, Vector3.right), 0.01f);
        }

        [Test]
        public void Drops_AreDeterministic_AndBounded()
        {
            MonsterDefinition slime = Def(MonsterKind.ManaSlime);
            MonsterDefinition bird = Def(MonsterKind.StormBird);

            int first = MonsterRules.RollDropCount(slime, 7936, 0);
            Assert.That(first, Is.InRange(1, 2));
            Assert.AreEqual(first, MonsterRules.RollDropCount(slime, 7936, 0));
            Assert.AreEqual(first, MonsterRules.RollDropCount(Def(MonsterKind.ManaSlime), 7936, 0));

            bool sawOne = false;
            bool sawTwo = false;
            for (int id = 0; id < 200; id++)
            {
                int count = MonsterRules.RollDropCount(slime, 7936, id);
                Assert.That(count, Is.InRange(1, 2));
                if (count == 1) sawOne = true;
                if (count == 2) sawTwo = true;
            }
            Assert.IsTrue(sawOne && sawTwo, "Slime drops 1 and 2 across 200 ids.");

            bool birdZero = false;
            bool birdOne = false;
            for (int id = 0; id < 200; id++)
            {
                int count = MonsterRules.RollDropCount(bird, 7936, id);
                Assert.That(count, Is.InRange(0, 1));
                if (count == 0) birdZero = true;
                if (count == 1) birdOne = true;
            }
            Assert.IsTrue(birdZero && birdOne, "Storm Bird has a real 75% chance.");

            var zeroChance = ScriptableObject.CreateInstance<MonsterDefinition>();
            zeroChance.Configure("x", "X", "", MonsterKind.ManaSlime, MonsterSkillKind.ManaBite, 10f, 0f, 1f, 0f, 1f, 1f, 1f, 0.2f, 5f, 5f, MonsterPartKind.ManaSlimeGel, 1, 2, 0f);
            var noPart = ScriptableObject.CreateInstance<MonsterDefinition>();
            noPart.Configure("y", "Y", "", MonsterKind.ManaSlime, MonsterSkillKind.ManaBite, 10f, 0f, 1f, 0f, 1f, 1f, 1f, 0.2f, 5f, 5f, MonsterPartKind.None, 1, 2, 1f);
            for (int id = 0; id < 50; id++)
            {
                Assert.AreEqual(0, MonsterRules.RollDropCount(zeroChance, 7936, id));
                Assert.AreEqual(0, MonsterRules.RollDropCount(noPart, 7936, id));
            }
            Assert.AreEqual(0, MonsterRules.RollDropCount(null, 7936, 0));
            Object.DestroyImmediate(zeroChance);
            Object.DestroyImmediate(noPart);

            bool differs = false;
            for (int id = 0; id < 50 && !differs; id++)
            {
                if (MonsterRules.RollDropCount(slime, 7936, id) != MonsterRules.RollDropCount(slime, 15855, id)) differs = true;
            }
            Assert.IsTrue(differs, "Different run seeds change the drop sequence.");

            uint state = 0u;
            uint a = MonsterRules.NextRandom(ref state);
            uint b = MonsterRules.NextRandom(ref state);
            Assert.AreNotEqual(0u, a);
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void MonsterHpLine_Formatting()
        {
            Assert.AreEqual("Mana Slime Lv 2: HP 7/12", MonsterRules.FormatMonsterHpLine("Mana Slime", 2, 7f, 12f));
            Assert.AreEqual("Mana Slime Lv 2: HP 0/12", MonsterRules.FormatMonsterHpLine("Mana Slime", 2, 0f, 12f));
            Assert.AreEqual("Royal Warden Lv 10: HP 120/120", MonsterRules.FormatMonsterHpLine("Royal Warden", 10, 120f, 120f));
            Assert.AreEqual("Storm Bird Lv 8: HP 7/22", MonsterRules.FormatMonsterHpLine("Storm Bird", 8, 6.5f, 22f));
            Assert.AreEqual("Water Crab Lv 8: HP 0/35", MonsterRules.FormatMonsterHpLine("Water Crab", 8, -4f, 35f));
        }
    }
}
```

หมายเหตุ: `ChooseSkill` มี overload เดียว `(MonsterDefinition def, float distance)` เท่านั้น (ไม่ใช้ overload 3-arg)

- [ ] **Step 3: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว (ก่อนสร้างไฟล์โค้ด)**

ตรวจ `unity status` ว่า Editor ว่าง → Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatRulesTests -o TestResults/p7-combat-rules-fail.xml`
Expected: FAIL — compile error (missing `CombatRules`, `MonsterDefinitions`, ฯลฯ)

- [ ] **Step 4: สร้าง `CombatTypes.cs`, `CombatRules.cs`, `MonsterRules.cs`, `MonsterDefinition.cs`, `MonsterDatabase.cs` + แก้ `DungeonTypes.cs` / `DungeonRules.cs`**

รายละเอียดตาม Global Constraints:
- `CombatTypes.cs`: enums + structs (`CarriedMonsterPart`, `DungeonPartEntry`) — implement `INetworkSerializable`/`IEquatable<T>`/`Equals(object)`/`GetHashCode` แบบเดียวกับ `CarriedRelic` ใน `DungeonTypes.cs`; `DungeonPartEntry.NetworkSerialize`: `SerializeValue(ref DropId)`, `SerializeValue(ref PartKind)`, `SerializeValue(ref Floor)`, `SerializeValue(ref Count)`, `SerializeValue(ref Position)` (ถ้า compile ไม่ผ่านให้ serialize `float x/y/z` แยก), `SerializeValue(ref Taken)`
- `CombatRules.cs`: constants + `FormatHpLine` (`Mathf.CeilToInt(Mathf.Max(0f, hp))`, `CultureInfo.InvariantCulture`) + `ResolveBodyPrompt` + `CarryHintText` + `DownedText` ตามที่ pin
- `MonsterRules.cs`: ทุกเมธอดตาม Interfaces + Global Constraints; helper `HorizontalDistance(a,b)` = `Vector2.Distance(new Vector2(a.x,a.z), new Vector2(b.x,b.z))`; `HorizontalAngleDegrees(forward, direction)`: flatten XZ; ถ้า `sqrMagnitude < 1e-8f` ของตัวใดตัวหนึ่ง → `0f`, ไม่งั้น `Vector3.Angle(fFlat, dFlat)`; `MaxHp/Damage` ใช้ `Mathf.Clamp(level, 1, MaxLevel)`; `def == null` → `0f`; `LightHitsToKill`: `def == null ? 0 : Mathf.CeilToInt(MaxHp(def, level) / CombatRules.MeleeDamage)`; `MonsterPrefabNameFor(None)` → `string.Empty`; `MonsterPrefabResourcePath(None)` → `string.Empty`; `MonsterCountForRoom`/`MonsterKindForSpawn` ตามตาราง; `PatrolTarget` ใช้ `Vector3.Lerp` แล้ว set `y = spawn.y`; `NextRandom`/`RollDropCount` ตามสูตรที่ pin
- `MonsterDefinition.cs`: ลอกจาก `ItemDefinition.cs` (fields `[SerializeField]`, properties, `Configure` clamp; `[CreateAssetMenu(menuName = "ChromaDemo/Monster Definition", fileName = "Monster")]`)
- `MonsterDatabase.cs`: ลอกจาก `ItemDatabase.cs` แต่โหลด `Resources.LoadAll<MonsterDefinition>(ResourcesFolder)`; sort by `Id` ordinal; dedupe by Id; `Find(MonsterKind kind)` = loop `_all` หาตัวแรกที่ `Kind == kind` (หรือ dictionary แยก); `FindById`/`FindByIndex`/`IndexOf`/`Reload`
- `DungeonTypes.cs`: ตามที่ pin (ห้ามเปลี่ยนค่า enum เดิม; `DungeonPlayerEntry` ctor default param `carrierClientId = NoCarrier`; `NetworkSerialize` เพิ่ม `serializer.SerializeValue(ref CarrierClientId);` หลัง `Status`; `Equals`/`GetHashCode` รวม `CarrierClientId`)
- `DungeonRules.cs`: เพิ่ม const/ฟิลด์/เมธอดตามที่ pin; `ResolveExitPrompt(bool, int)` เดิมไม่แก้; เพิ่ม overload 4-arg; `ResolveFinaleAltarPrompt(bool, int)` เดิมเปลี่ยนเป็น delegate ไป 3-arg (`bossDefeated: false`); `FormatStatusLine` เพิ่ม `case DungeonPlayerStatus.Body: return BodyStatusText;`

- [ ] **Step 5: สร้าง `MonsterCatalogBuilder.cs` + build assets**

- `Assets/Editor/MonsterCatalogBuilder.cs` ใน `namespace ChromaDemo.EditorTools`: `public const string MonstersDir = "Assets/Resources/Monsters";` paths `ManaSlimePath = MonstersDir + "/mana_slime.asset"`, `StormBirdPath`, `WaterCrabPath`, `RoyalWardenPath` (ใช้ id เป็นชื่อไฟล์); `RebuildFromMenu()` → `Build()`; `Build()`: `Directory.CreateDirectory(MonstersDir); AssetDatabase.Refresh();` upsert 4 asset ด้วย `CreateOrUpdate(path, id, displayName, description, kind, skill, baseHp, hpPerLevel, baseDamage, damagePerLevel, moveSpeed, attackRange, attackInterval, windup, aggroRange, leashRange, dropPart, dropMin, dropMax, dropChance)` ตามตาราง pinned (description สั้น ๆ อังกฤษ เช่น `"A mana-fed slime. Its bite drains mana."`, `"A storm-touched bird that fires gust bolts."`, `"An armored crab that sprays a cone of water."`, `"The cursed warden of the royal altar."`), `AssetDatabase.SaveAssets/Refresh`, `MonsterDatabase.Reload()`, `Debug.Log("[MonsterCatalogBuilder] Built " + MonstersDir)`, return `new[] { slime, bird, crab, boss }`

ตรวจ `unity status` → เรียกเมนู **ChromaDemo > Combat > Rebuild Monster Catalog** (หรือ `unity command`) → ต้องได้ `Assets/Resources/Monsters/{mana_slime,storm_bird,water_crab,royal_warden}.asset`

- [ ] **Step 6: รันเทสต์เพื่อยืนยันผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatRulesTests -o TestResults/p7-combat-rules-pass.xml` และ `--filter ChromaDemo.Tests.MonsterRulesTests -o TestResults/p7-monster-rules-pass.xml`
Expected: PASS (6 + 6 = 12)

- [ ] **Step 7: Commit** — ข้าม (ไม่มี git)

---

### Task 2: ต่อยอด `PlayerInventory` — ชิ้นส่วนมอนในกระเป๋า/น้ำหนัก + `ServerDropAllCarried` + `ServerDrainMana`

**Files:**
- Modify: `Assets/Scripts/Items/PlayerInventory.cs`
- Test: `Assets/Tests/PlayMode/PlayerInventoryCombatTests.cs` (พอร์ต 47941)

**Interfaces:**
- Consumes: `CombatTypes.cs` (`CarriedMonsterPart`, `MonsterPartKind`), `MonsterRules.PartWeight/PartDisplayName`, `ItemRules` (`WeightEpsilon`, `CapacityFor`, `ManaPotionWeight`), `DungeonRules.RelicWeight`, ของเดิม `PlayerInventory`
- Produces (บน `PlayerInventory`):
  - `public int PartStackCount => _parts.Count;`
  - `public int MonsterPartCount` (ผลรวม `Count` ของทุก stack)
  - `public float MonsterPartsWeight` (ผลรวม `Count * MonsterRules.PartWeight(PartKind)`)
  - `public MonsterPartKind GetPartKind(int index)` (นอกช่วง → `MonsterPartKind.None`)
  - `public int GetPartCount(int index)` (นอกช่วง → 0)
  - `public int CountOfPart(MonsterPartKind kind)` (ผลรวมหน่วยของ kind นั้น)
  - `public bool ServerAddMonsterPart(MonsterPartKind kind, int count)` (server/spawned; `kind == None || count <= 0` → false; มี stack ของ kind อยู่ → เขียน `_parts[i] = new CarriedMonsterPart(kind, old + count)`; ไม่งั้น `_parts.Add(new CarriedMonsterPart(kind, count))`; คืน true)
  - `public int ServerClearMonsterParts()` (คืนจำนวนหน่วยที่ล้าง)
  - `public bool ServerDropAllCarried()` (server/spawned → `true`; `_items.Clear(); _relics.Clear(); _parts.Clear(); _selectedIndex.Value = -1; _manaPotions.Value = 0;` — **ไม่แตะ** `_mana`, `_stamina`, `_bagLevel`)
  - `public float ServerDrainMana(float amount)` (server/spawned; `amount <= 0` → 0; `drained = Mathf.Min(_mana.Value, amount); _mana.Value -= drained; return drained;`)
  - `Weight` getter: `total += MonsterPartsWeight;`
  - `ResetToStartingState()`: เพิ่ม `_parts.Clear();`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `PlayerInventoryCombatTests.cs`**

```csharp
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryCombatTests
    {
        private const ushort TestPort = 47941;
        private GameObject _managerGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private EconomyManager _economy;
        private GameObject _economyGo;

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost(int startingMoney = 100)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null) _inventory = _player.GetComponent<PlayerInventory>();
                if (_player == null || _inventory == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned && _inventory.BoundEconomy == _economy, 3f);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_floorGo != null) Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_MonsterParts_StackByKind_CountAndWeight()
        {
            yield return StartHost();
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0f, _inventory.MonsterPartsWeight, 0.0001f);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.AreEqual(1, _inventory.PartStackCount);
            Assert.AreEqual(1.0f, _inventory.MonsterPartsWeight, 0.0001f);
            Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, _inventory.GetPartKind(0));
            Assert.AreEqual(2, _inventory.GetPartCount(0));
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            Assert.AreEqual(1, _inventory.PartStackCount, "Same kind stacks into one entry.");
            Assert.AreEqual(3, _inventory.GetPartCount(0));
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 2));
            Assert.AreEqual(2, _inventory.PartStackCount);
            Assert.AreEqual(5, _inventory.MonsterPartCount);
            Assert.AreEqual(2.0f, _inventory.Weight, 0.0001f, "1.5 + 2 * 0.25 = 2.0");

            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.None, 1));
            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 0));
            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, -2));
            Assert.AreEqual(5, _inventory.MonsterPartCount);
            Assert.AreEqual(0f, _inventory.GetPartKind(99) == MonsterPartKind.None ? 0f : 1f, 0.0001f);
            Assert.AreEqual(0, _inventory.GetPartCount(99));
            Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));

            int cleared = _inventory.ServerClearMonsterParts();
            Assert.AreEqual(5, cleared);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_MonsterParts_CountTowardCapacity_AndTooHeavy()
        {
            yield return StartHost();
            Assert.AreEqual(10f, _inventory.Capacity, 0.0001f);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 20);
            Assert.AreEqual(10f, _inventory.Weight, 0.0001f);
            Assert.IsFalse(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel) > _inventory.Capacity + ItemRules.WeightEpsilon);

            _inventory.ServerClearMonsterParts();
            _inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6);
            Assert.AreEqual(9f, _inventory.Weight, 0.0001f);
            Assert.IsTrue(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel) <= _inventory.Capacity + ItemRules.WeightEpsilon, "0.5 kg still fits.");
            Assert.IsTrue(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.WardenCrownShard) > _inventory.Capacity + ItemRules.WeightEpsilon, "1.5 kg overflows.");


        }

        [UnityTest]
        public IEnumerator Host_DropAllCarried_ClearsItemsRelicsPartsPotions_KeepsManaStaminaBag()
        {
            yield return StartHost(startingMoney: 100);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            _inventory.ServerAddRelic(1);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.GreaterOrEqual(_inventory.SelectedIndex, 0);
            float drained = _inventory.ServerDrainMana(30f);
            Assert.AreEqual(30f, drained, 0.0001f);
            float manaBefore = _inventory.Mana;
            float staminaBefore = _inventory.Stamina;

            Assert.IsTrue(_inventory.ServerDropAllCarried());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(1, _inventory.BagLevel, "Bag upgrade is permanent.");
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.That(_inventory.Mana, Is.InRange(manaBefore, manaBefore + 1f), "Mana is kept.");
            Assert.That(_inventory.Stamina, Is.InRange(staminaBefore, staminaBefore + 1f), "Stamina is kept.");
        }

        [UnityTest]
        public IEnumerator Host_DrainMana_ClampsAtZero_AndRejectsNonServer()
        {
            yield return StartHost();
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(30f, _inventory.ServerDrainMana(30f), 0.0001f);
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(70f, _inventory.ServerDrainMana(500f), 0.0001f);
            Assert.AreEqual(0f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(10f), 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(0f), 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(-5f), 0.0001f);

            var go = new GameObject("UnspawnedInventory");
            PlayerInventory unspawned = go.AddComponent<PlayerInventory>();
            Assert.AreEqual(0f, unspawned.ServerDrainMana(10f), 0.0001f);
            Assert.IsFalse(unspawned.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            Assert.IsFalse(unspawned.ServerDropAllCarried());
            Assert.AreEqual(0, unspawned.ServerClearMonsterParts());
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Host_ResetForNewRound_ClearsParts_AndRestoresDefaults()
        {
            yield return StartHost(startingMoney: 100);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            _inventory.ServerAddRelic(2);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            _inventory.ServerDrainMana(40f);
            Assert.IsTrue(_inventory.ServerResetForNewRound());
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(100f, _inventory.Stamina, 0.01f);
        }
    }
}
```

- [ ] **Step 2: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryCombatTests -o TestResults/p7-inv-combat-fail.xml`
Expected: FAIL — compile error (missing `MonsterPartKind`, `ServerAddMonsterPart`, ฯลฯ)

- [ ] **Step 3: แก้ `PlayerInventory.cs` ตาม Interfaces**

เพิ่ม `using` เดิมครบ; `_parts` เป็น `NetworkList<CarriedMonsterPart>` (Everyone read, Server write) วางถัดจาก `_relics`; implement properties/methods; `Weight` เพิ่ม `total += MonsterPartsWeight;` ก่อน `return`; `ResetToStartingState()` เพิ่ม `_parts.Clear();` — ห้ามแก้ logic เดิมของการซื้อ/ใช้/ทิ้ง/มานา/Stamina/relic

- [ ] **Step 4: รันเทสต์เพื่อยืนยันผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryCombatTests -o TestResults/p7-inv-combat-pass.xml` และ `--filter ChromaDemo.Tests.PlayerInventoryHostTests -o TestResults/p7-inv-host-pass.xml` และ `--filter ChromaDemo.Tests.PlayerInventoryDungeonTests -o TestResults/p7-inv-dungeon-pass.xml` และ `--filter ChromaDemo.Tests.PlayerInventoryResetTests -o TestResults/p7-inv-reset-pass.xml`
Expected: PASS ทุกชุด (5 ใหม่ + เดิมไม่พัง)

- [ ] **Step 5: Commit** — ข้าม (ไม่มี git)

---

### Task 3: `DungeonManager` ร่าง/แบก/วาง/ชุบ/ชิ้นส่วน/บอส + `TryFinishRun` ไวป์ + `EconomyManager.ServerTriggerWipe` + Wipe reason ใน Lobby/Economy + แก้เทสต์เดิม 1 method

**Files:**
- Modify: `Assets/Scripts/Dungeon/DungeonManager.cs`, `Assets/Scripts/Economy/EconomyTypes.cs`, `Assets/Scripts/Economy/EconomyRules.cs`, `Assets/Scripts/Economy/EconomyManager.cs`, `Assets/Scripts/Lobby/LobbyRules.cs`, `Assets/Scripts/Lobby/LobbyManager.cs`
- Modify test: `Assets/Tests/PlayMode/DungeonManagerHostTests.cs` (เฉพาะ method `Host_MarkDead_EndsNightWhenAllOut_AndTeleportsHome` → `Host_MarkDead_SoloPlayer_BecomesBody_AndWipes`)
- Test: `Assets/Tests/PlayMode/DungeonBodyReviveTests.cs` (พอร์ต 47942), `Assets/Tests/PlayMode/DungeonWipeTests.cs` (พอร์ต 47943)

**Interfaces:**
- Consumes: Task 1 (`DungeonPlayerStatus.Body`, `DungeonPlayerEntry.CarrierClientId/NoCarrier`, `DungeonActionResult` 22..28, `DungeonRules.ReviveSpawnPosition/ReviveSpawnYaw`, `DungeonPartEntry`); Task 2 (`PlayerInventory.ServerAddMonsterPart/ServerDropAllCarried/ServerResetForNewRound/MonsterPartCount`); ของเดิม `DungeonManager` (`_players`, `_relics`, `TryFinishRun`, `ServerEndRun`, `UpdateServer`, `EnsureEconomy`, `GetPlayerInventory`, `TeleportClient`), `EconomyManager` (`_gameOver`, `_gameOverReason`, `GameOverStarted`, `EnsureFarm`), `LobbyManager` (`EnterGameOver`, `HandleEconomyGameOver`, `ServerStartRound`), `LobbyRules`, `EconomyRules`
- Produces (บน `DungeonManager`):
  - Fields: `NetworkList<DungeonPartEntry> _parts` (Everyone/Server), `NetworkVariable<bool> _bossDefeated` (Everyone/Server, default false), `HashSet<ulong> _syntheticParticipants`, `bool _wiping`
  - Properties: `public int PartCount => _parts.Count;`, `public bool BossDefeated => _bossDefeated.Value;`
  - Events: `event Action<ulong, int> PlayerDowned` (clientId, floor); `event Action<ulong, ulong> PlayerRevived` (revivedClientId, carrierClientId); `event Action<ulong, ulong> BodyPickedUp` (bodyClientId, carrierClientId); `event Action<ulong, ulong, int> BodyDropped` (bodyClientId, carrierClientId, floor); `event Action<ulong> PlayerLeftBehind`; `event Action WipeStarted`; `event Action BossDefeatedEvent` — **หมายเหตุ: ใช้ชื่อ `BossDefeatedEvent` เป็น event** (property ชื่อ `BossDefeated`); `event Action<ushort, ulong> PartTaken` (dropId, clientId); `event Action<ushort, MonsterPartKind, int> PartDropAdded` (dropId, kind, count)
  - Queries: `public DungeonPartEntry GetPart(int index)`; `public bool TryGetPart(ushort dropId, out DungeonPartEntry entry)`; `public bool IsPartTaken(ushort dropId)`; `public int GetPlayerNumber(ulong clientId)` (index+1, ไม่พบ → 0); `public bool IsCarryingBody(ulong carrierClientId)`; `public bool TryGetCarriedBody(ulong carrierClientId, out ulong bodyClientId)`
  - Server methods:
    - `public int ServerAddPartDrop(MonsterPartKind kind, int count, int floor, Vector3 position)` — คืน dropId (0-based = index ก่อน add); `-1` ถ้า `!IsSpawned || !IsServer || !_isActive.Value || kind == MonsterPartKind.None || count <= 0`; clamp floor 1..5; `_parts.Add(new DungeonPartEntry(dropId, kind, floor, count, position, false)); PartDropAdded?.Invoke(dropId, kind, count);`
    - `public DungeonActionResult ServerPickupPart(ushort dropId, ulong clientId)` — ลำดับเช็คเหมือน `ServerPickupRelic`: NotServer → NotActive → NoParticipant (clientId ไม่อยู่ใน `_players`) → AlreadyOut (status != InDungeon) → InvalidPart (ไม่พบ dropId) → PartTaken (Taken) → NotOnFloor (entry.Floor != player.Floor) → NoInventory (inventory null/!IsSpawned) → TooHeavy (`inventory.Weight + MonsterRules.PartWeight(kind) * count > inventory.Capacity + ItemRules.WeightEpsilon`) → `inventory.ServerAddMonsterPart(kind, count)` (false → NoInventory); set `entry.Taken = true; _parts[index] = entry; PartTaken?.Invoke(dropId, clientId); return Ok;`
    - `public DungeonActionResult ServerPickupBody(ulong bodyClientId, ulong carrierClientId)` — NotServer → NotActive → carrier NoParticipant → carrier status != InDungeon → AlreadyOut → body ไม่พบ/status != Body → InvalidBody → body.CarrierClientId != NoCarrier → BodyTaken → `IsCarryingBody(carrierClientId)` → AlreadyCarrying → body.Floor != carrier.Floor → NotOnFloor; สำเร็จ: `_players[bodyIndex] = new DungeonPlayerEntry(bodyClientId, body.Floor, Body, carrierClientId); BodyPickedUp?.Invoke(bodyClientId, carrierClientId); return Ok;`
    - `public DungeonActionResult ServerDropBody(ulong carrierClientId)` — NotServer → NotActive → carrier NoParticipant → carrier status != InDungeon → AlreadyOut → ไม่พบร่างที่ `CarrierClientId == carrierClientId` → NotCarrying; สำเร็จ: body.Floor = carrier.Floor, CarrierClientId = NoCarrier; `BodyDropped?.Invoke(bodyId, carrierClientId, carrier.Floor); return Ok;`
    - `public DungeonActionResult ServerReviveCarriedBody(ulong carrierClientId)` — NotServer → NotActive → carrier NoParticipant → carrier status != InDungeon → AlreadyOut → carrier.Floor != 1 → NotOnFloor → ไม่พบร่างที่แบก → NotCarrying; สำเร็จ: `_players[bodyIndex] = new DungeonPlayerEntry(bodyId, 1, InDungeon, NoCarrier);` `PlayerStateChanged?.Invoke(bodyId, InDungeon, 1)` → `PlayerRevived?.Invoke(bodyId, carrierClientId)` → teleport body player ไป `DungeonRules.ReviveSpawnPosition(run floor 1 layout)` yaw `DungeonRules.ReviveSpawnYaw` (ใช้ `TeleportClient(bodyId, ...)`) → ถ้ามี `PlayerCombat` บน PlayerObject ของ bodyId → `combat.ServerRevive()` (null-safe; ยังไม่มีคลาสใน Task 3 ให้เขียนแบบ generic ผ่าน `GetComponent<PlayerCombat>()`? — **ห้ามอ้าง type ที่ยังไม่มีใน Task 3**: ให้เพิ่ม helper `private void TryResetOrRevivePlayerComponent(ulong clientId)`? ทางออกที่สะอาด: ใน Task 3 เขียน `TryGetPlayerObject(clientId, out GameObject playerObject)` และ **ยังไม่เรียก PlayerCombat** — Task 4 จะเพิ่มบรรทัดเรียก `PlayerCombat.ServerRevive()`/`ServerResetHp()` ในจุดที่กำหนด (ดู Task 4 Interfaces) ; ห้ามคอมไพล์ไม่ผ่านระหว่าง Task 3); `return Ok;`
    - `public bool ServerMarkBossDefeated()` — `!IsSpawned || !IsServer || !_isActive.Value || _bossDefeated.Value` → false; `_bossDefeated.Value = true; BossDefeatedEvent?.Invoke(); return true;`
    - `public bool ServerAddTestParticipant(ulong clientId)` — ตาม Global Constraints (TEST SEAM)
    - `public DungeonActionResult ServerMarkDead(ulong clientId)` — **เปลี่ยนความหมาย**: validation เดิม (NotServer/NotActive/NoParticipant/AlreadyOut เมื่อ status != InDungeon); สำเร็จ: (1) `ReleaseCarriedBodies(clientId, entry.Floor)` (ร่างที่คนนี้แบกหลุดที่ชั้นนี้ + `BodyDropped`), (2) `_players[index] = new DungeonPlayerEntry(clientId, entry.Floor, DungeonPlayerStatus.Body, NoCarrier)`, (3) `PlayerStateChanged?.Invoke(clientId, Body, entry.Floor)` + `PlayerDowned?.Invoke(clientId, entry.Floor)`, (4) `TryFinishRun()`, return Ok
  - Client request methods + `[ServerRpc(RequireOwnership = false)]` (ใช้ `rpcParams.Receive.SenderClientId`): `RequestPickupPart(ushort dropId)` → `ServerPickupPart(dropId, sender)`; `RequestPickupBody(ulong bodyClientId)` → `ServerPickupBody(bodyClientId, sender)`; `RequestDropBody()` → `ServerDropBody(sender)`; `RequestReviveCarried()` → `ServerReviveCarriedBody(sender)` — ทุกตัวเช็ค `!IsSpawned || NetworkManager == null || !NetworkManager.IsListening → return` แบบเดียวกับ `RequestDescend`
  - พฤติกรรมที่แก้ในเมธอดเดิม:
    - `OnNetworkSpawn` (server): `_parts.Clear(); _bossDefeated.Value = false; _syntheticParticipants.Clear(); _wiping = false;`
    - `ServerStartRun`: reset (`_parts.Clear(); _bossDefeated.Value = false; _syntheticParticipants.Clear(); _wiping = false;`) ร่วมกับ `_relics.Clear()`; หลัง `AddParticipantInternal` ทุกคน + `_isActive.Value = true` → reset HP (Task 4 จะเพิ่มบรรทัด `PlayerCombat.ServerResetHp()`; Task 3 ไม่มี)
    - `ServerDescend` / `ServerAscend`: หลังอัปเดต entry ของ carrier & `PlayerStateChanged(carrier)` → เรียก `MoveCarriedBody(clientId, next)` (อัปเดต floor ของร่างที่ `CarrierClientId == clientId` เป็น `next` + `PlayerStateChanged(bodyId, Body, next)`) → teleport carrier
    - `ServerExtract`: เพิ่มเช็คหลัง `NotOnFloor`: ถ้า `IsCarryingBody(clientId)` → `return DungeonActionResult.CarryingBody;` (ไม่เปลี่ยนสถานะ/ไม่ teleport)
    - `UpdateServer` sweep: ข้าม entry ที่ `_syntheticParticipants.Contains(id)`; InDungeon ที่หลุด → `ReleaseCarriedBodies(id, entry.Floor)` แล้ว mark Extracted เหมือนเดิม; **เพิ่ม** Body ที่หลุด → `MarkBodyAbandoned(i)`; `changed → TryFinishRun()`
    - `ServerEndRun`: ก่อน teleport/clear: ถ้า `_wiping` → แปลง Body ทุกตัวเป็น Dead เงียบ ๆ (`_players[i] = new entry(clientId, floor, Dead, NoCarrier)`, ไม่ fire `PlayerLeftBehind`, ไม่ drop ของ เพราะ wipe รีเซ็ตกระเป๋าอยู่แล้ว); ถ้าไม่ `_wiping` → Body ทุกตัว `MarkBodyAbandoned(i)`; teleport entry ที่ status เป็น `InDungeon || Dead || Body` กลับบ้าน (เหมือนเดิม + Body); `_isActive=false; _players.Clear(); _relics.Clear(); _parts.Clear(); _syntheticParticipants.Clear(); _runDay=0; _runSeed=0; _bossDefeated.Value=false;` ... `RunEnded` ถ้าเดิม active
    - `TryFinishRun` ใหม่ (อัลกอริทึม): snapshot; `if (snapshot.Count == 0) return;` นับ `anyInDungeon`, `anyBody`, `anyExtracted`; `if (anyInDungeon) return;` `if (anyBody) { if (!anyExtracted) { HandleWipe(); return; } AbandonBodies(); }` แล้วต่อ logic เดิม: `_finishing = true; ended = _cycle != null && _cycle.IsSpawned ? _cycle.ServerEndNight() : false; if (!ended && IsSpawned && IsServer) ServerEndRun(); _finishing = false;`
    - `AbandonBodies()`: วน `i` → ถ้า `Status == Body` → `MarkBodyAbandoned(i)`
    - `MarkBodyAbandoned(int index)`: `entry.Status != Body → false`; `_players[index] = new DungeonPlayerEntry(entry.ClientId, entry.Floor, Dead, NoCarrier)`; `PlayerStateChanged?.Invoke(..., Dead, floor)`; `PlayerLeftBehind?.Invoke(entry.ClientId)`; inventory = `GetPlayerInventory(entry.ClientId)` → ถ้า != null && IsSpawned → `inventory.ServerDropAllCarried()`; return true
    - `ReleaseCarriedBodies(ulong carrierClientId, int floor)`: ตามด้านบน (ไม่สนว่าคนแบกอยู่สถานะอะไร)
    - `MoveCarriedBody(ulong carrierClientId, int newFloor)`: ตามด้านบน
    - `HandleWipe()`:
      ```
      if (!IsSpawned || !IsServer || _wiping) return;
      _wiping = true;
      WipeStarted?.Invoke();
      EconomyManager economy = EnsureEconomy();
      bool triggered = false;
      if (economy != null && economy.IsSpawned)
      {
          EconomyActionResult r = economy.ServerTriggerWipe();
          triggered = r == EconomyActionResult.Ok || r == EconomyActionResult.GameOver;
      }
      // LobbyManager (ถ้ามี) เข้า EnterGameOver → เรียก ServerEndRun เองแบบ re-entrant ระหว่างนี้
      if (IsSpawned && IsServer && _isActive.Value) ServerEndRun();
      if (!triggered && _cycle != null && _cycle.IsSpawned) _cycle.ServerEndNight();
      ResetConnectedPlayersForWipe(); // ทุก client ที่เชื่อมต่อ + PlayerObject: inventory.ServerResetForNewRound() (ถ้า spawned); (Task 4 เพิ่ม combat.ServerResetHp())
      _wiping = false;
      ```
      หมายเหตุ: `ResetConnectedPlayersForWipe` ต้องเรียกหลัง `ServerEndRun` (ซึ่ง `_wiping` ยัง true อยู่ ทำให้ ServerEndRun แปลง Body→Dead เงียบ ๆ) — และถ้า `ServerTriggerWipe` → lobby `EnterGameOver` → `ServerEndRun` ไปก่อนแล้ว `_isActive` เป็น false → เราข้าม
  - `EconomyTypes.cs`: `GameOverReason { None = 0, DebtCeiling = 1, OverdueRounds = 2, Wipe = 3 }`
  - `EconomyManager`: `public EconomyActionResult ServerTriggerWipe()` — `!IsSpawned || !IsServer → NotServer`; `_gameOver.Value → return GameOver` (ไม่ fire event ซ้ำ); `_gameOver.Value = true; _gameOverReason.Value = GameOverReason.Wipe; GameOverStarted?.Invoke(GameOverReason.Wipe); return Ok;` (**ไม่** เรียก `FarmManager.ServerSetSeized`)
  - `EconomyRules.GameOverMessage`: `case GameOverReason.Wipe: return "GAME OVER - The party was wiped in the dungeon";`
  - `LobbyRules.FormatGameOverTitle`: `case GameOverReason.Wipe: return "GAME OVER - Party wiped in the dungeon";`
  - `LobbyManager.ServerStartRound` loop ผู้เล่น: หลัง `inventory.ServerResetForNewRound()` เพิ่ม `PlayerCombat` reset (Task 4 จะเพิ่ม — Task 3 ห้ามอ้าง type ที่ยังไม่มี)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `DungeonBodyReviveTests.cs`**

โครง harness ลอกจาก `DungeonManagerHostTests` (`StartHost` สร้าง NetworkManager + transport + player prefab + cycle/economy/dungeon prefabs จาก Resources, Spawn(true) ทีละตัว, `EnterNight()` = `_cycle.ServerConfigureDayDuration(0.35f)` + รอ `Night && dungeon.IsActive`, `CleanupAfterTest` เหมือนเดิม, พอร์ต **47942**) + helpers:
```csharp
private const ulong SynA = 7UL;
private const ulong SynB = 8UL;

private void AddSynthetic(ulong clientId)
{
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(clientId), "Synthetic participant must be accepted.");
}
```
(ใช้ `_manager.LocalClientId` เป็น host, `_dungeon`, `_cycle`, `_economy`, `_agent`, `_inventory`, `_player` fields เหมือน `DungeonManagerHostTests`)

 เมธอด (7):
```csharp
[UnityTest]
public IEnumerator Host_MarkDead_BecomesBody_NotOut_AndBlocksExtract()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    int downed = 0; ulong downedId = ulong.MaxValue; int downedFloor = 0;
    _dungeon.PlayerDowned += (id, floor) => { downed++; downedId = id; downedFloor = floor; };
    int ended = 0; _dungeon.RunEnded += () => ended++;

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.IsTrue(_dungeon.TryGetPlayer(host, out DungeonPlayerEntry body));
    Assert.AreEqual(DungeonPlayerStatus.Body, body.Status);
    Assert.AreEqual((byte)1, body.Floor);
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, body.CarrierClientId);
    Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);
    Assert.AreEqual("Down", DungeonRules.FormatStatusLine(_dungeon.LocalPlayerStatus));
    Assert.IsTrue(_dungeon.IsActive, "A teammate is still alive: the run continues.");
    Assert.AreEqual(1, downed);
    Assert.AreEqual(host, downedId);
    Assert.AreEqual(1, downedFloor);
    Assert.AreEqual(0, ended);
    Assert.IsFalse(_economy.IsGameOver);
    Assert.IsFalse(_dungeon.IsOut(host));

    Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerExtract(host));
    Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerDescend(host));
}

[UnityTest]
public IEnumerator Host_PickupBody_Validates_AndCarries()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    AddSynthetic(SynB);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
    int picked = 0; ulong pickedBody = ulong.MaxValue; ulong pickedCarrier = ulong.MaxValue;
    _dungeon.BodyPickedUp += (b, c) => { picked++; pickedBody = b; pickedCarrier = c; };
    int dropped = 0; _dungeon.BodyDropped += (b, c, f) => dropped++;

    Assert.AreEqual(DungeonActionResult.InvalidBody, _dungeon.ServerPickupBody(host, host));
    Assert.AreEqual(DungeonActionResult.InvalidBody, _dungeon.ServerPickupBody(999UL, host));

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
    Assert.AreEqual(1, picked);
    Assert.AreEqual(SynA, pickedBody);
    Assert.AreEqual(host, pickedCarrier);
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry carried));
    Assert.AreEqual(host, carried.CarrierClientId);
    Assert.IsTrue(_dungeon.IsCarryingBody(host));
    Assert.IsTrue(_dungeon.TryGetCarriedBody(host, out ulong carriedId));
    Assert.AreEqual(SynA, carriedId);
    Assert.AreEqual(2, _dungeon.GetPlayerNumber(SynA));
    Assert.AreEqual(0, _dungeon.GetPlayerNumber(999UL));

    Assert.AreEqual(DungeonActionResult.BodyTaken, _dungeon.ServerPickupBody(SynA, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynB));
    Assert.AreEqual(DungeonActionResult.AlreadyOut, _dungeon.ServerPickupBody(SynB, SynB), "A body cannot carry.");
    Assert.AreEqual(DungeonActionResult.AlreadyCarrying, _dungeon.ServerPickupBody(SynB, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
    Assert.AreEqual(1, dropped);
    Assert.IsFalse(_dungeon.IsCarryingBody(host));
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry afterDrop));
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, afterDrop.CarrierClientId);
    Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerDropBody(host));
}

[UnityTest]
public IEnumerator Host_CarriedBody_FollowsFloors_AndIsDroppedWhenCarrierDies()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry on2));
    Assert.AreEqual((byte)2, on2.Floor);
    Assert.AreEqual(host, on2.CarrierClientId);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry on3));
    Assert.AreEqual((byte)3, on3.Floor);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry back2));
    Assert.AreEqual((byte)2, back2.Floor);

    int droppedFloor = -1; ulong droppedBody = ulong.MaxValue; ulong droppedCarrier = ulong.MaxValue;
    _dungeon.BodyDropped += (b, c, f) => { droppedBody = b; droppedCarrier = c; droppedFloor = f; };
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(SynA, droppedBody);
    Assert.AreEqual(host, droppedCarrier);
    Assert.AreEqual(2, droppedFloor);
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry released));
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, released.CarrierClientId);
    Assert.AreEqual((byte)2, released.Floor);
    // Both participants are bodies now → wipe (economy has no lobby here).
    Assert.IsTrue(_economy.IsGameOver);
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.IsFalse(_dungeon.IsActive);
}

[UnityTest]
public IEnumerator Host_ReviveCarriedBody_RequiresFloor1AndCarrying_RevivesInPlace()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerReviveCarriedBody(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerReviveCarriedBody(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));

    int revived = 0; ulong revivedId = ulong.MaxValue; ulong reviveCarrier = ulong.MaxValue;
    _dungeon.PlayerRevived += (id, carrier) => { revived++; revivedId = id; reviveCarrier = carrier; };
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(host));
    Assert.AreEqual(1, revived);
    Assert.AreEqual(SynA, revivedId);
    Assert.AreEqual(host, reviveCarrier);
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry alive));
    Assert.AreEqual(DungeonPlayerStatus.InDungeon, alive.Status);
    Assert.AreEqual((byte)1, alive.Floor);
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, alive.CarrierClientId);
    Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus, "The carrier stays in the dungeon.");
    Assert.AreEqual(DungeonActionResult.NotCarrying, _dungeon.ServerReviveCarriedBody(host));

    // Extract while carrying is rejected; dropping then extracting abandons the body.
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(SynA));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(SynA, host));
    Assert.AreEqual(DungeonActionResult.CarryingBody, _dungeon.ServerExtract(host));
    Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
    int leftBehind = 0; ulong leftId = ulong.MaxValue;
    _dungeon.PlayerLeftBehind += id => { leftBehind++; leftId = id; };
    int ended = 0; _dungeon.RunEnded += () => ended++;
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
    Assert.AreEqual(1, leftBehind);
    Assert.AreEqual(SynA, leftId);
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry abandoned));
    Assert.AreEqual(DungeonPlayerStatus.Dead, abandoned.Status);
    Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
    Assert.AreEqual(2, _cycle.DayNumber);
    Assert.AreEqual(1, ended);
    Assert.IsFalse(_economy.IsGameOver, "Escaped + left body is not a wipe.");
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_LeftBehindBody_LosesCarriedItems_WhileEscapedKeepsTheirs()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    _inventory.ServerAddRelic(1);
    _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
    Assert.AreEqual(1, _inventory.RelicCount);
    Assert.AreEqual(2, _inventory.MonsterPartCount);

    int leftBehind = 0; ulong leftId = ulong.MaxValue;
    _dungeon.PlayerLeftBehind += id => { leftBehind++; leftId = id; };
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(0, leftBehind);
    Assert.AreEqual(1, _inventory.RelicCount, "Items stay on the body until it is abandoned.");
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(SynA));
    Assert.AreEqual(1, leftBehind);
    Assert.AreEqual(host, leftId);
    Assert.AreEqual(0, _inventory.RelicCount, "Left behind = empty-handed next day.");
    Assert.AreEqual(0, _inventory.MonsterPartCount);
    Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
    Assert.IsTrue(_dungeon.TryGetPlayer(host, out DungeonPlayerEntry dead));
    Assert.AreEqual(DungeonPlayerStatus.Dead, dead.Status);
    Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
    Assert.AreEqual(2, _cycle.DayNumber);
    Assert.IsFalse(_economy.IsGameOver);
    Assert.IsTrue(_dungeon.TryGetPlayer(SynA, out DungeonPlayerEntry escaped));
    Assert.AreEqual(DungeonPlayerStatus.Extracted, escaped.Status);
    _cycle.ServerConfigureDayDuration(10f);
    yield return null;
    AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
}

[UnityTest]
public IEnumerator Host_BodyAbandoned_WhenNightForceEnded_AndEventsFireOnce()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    AddSynthetic(SynA);
    _inventory.ServerAddRelic(1);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    int leftBehind = 0; _dungeon.PlayerLeftBehind += _ => leftBehind++;
    int ended = 0; _dungeon.RunEnded += () => ended++;
    Assert.IsTrue(_cycle.ServerEndNight());
    Assert.AreEqual(1, leftBehind);
    Assert.AreEqual(1, ended);
    Assert.AreEqual(0, _inventory.RelicCount);
    Assert.IsFalse(_dungeon.IsActive);
    Assert.AreEqual(0, _dungeon.PlayerCount);
    Assert.AreEqual(0, _dungeon.PartCount);
    Assert.AreEqual(0, _dungeon.RelicCount);
    Assert.IsFalse(_dungeon.IsActive);
    AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_PartDrop_AddPickupTooHeavyAndTaken()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    int added = 0; ushort addedId = 0; MonsterPartKind addedKind = MonsterPartKind.None; int addedCount = 0;
    _dungeon.PartDropAdded += (id, kind, count) => { added++; addedId = id; addedKind = kind; addedCount = count; };
    Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.None, 1, 1, Vector3.zero));
    Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 0, 1, Vector3.zero));

    Vector3 pos = new Vector3(301f, 0.3f, 2f);
    int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 2, 1, pos);
    Assert.AreEqual(0, dropId);
    Assert.AreEqual(1, _dungeon.PartCount);
    Assert.AreEqual(1, added);
    Assert.AreEqual((ushort)0, addedId);
    Assert.AreEqual(MonsterPartKind.ManaSlimeGel, addedKind);
    Assert.AreEqual(2, addedCount);
    DungeonPartEntry entry = _dungeon.GetPart(0);
    Assert.AreEqual((ushort)0, entry.DropId);
    Assert.AreEqual(MonsterPartKind.ManaSlimeGel, entry.PartKind);
    Assert.AreEqual((byte)1, entry.Floor);
    Assert.AreEqual((ushort)2, entry.Count);
    Assert.AreEqual(pos, entry.Position);
    Assert.IsFalse(entry.Taken);
    Assert.IsFalse(_dungeon.IsPartTaken(0));

    int taken = 0; ushort takenId = 0; ulong takenBy = ulong.MaxValue;
    _dungeon.PartTaken += (id, by) => { taken++; takenId = id; takenBy = by; };
    Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerPickupPart(0, 999UL));
    Assert.AreEqual(DungeonActionResult.InvalidPart, _dungeon.ServerPickupPart(99, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart(0, host));
    Assert.AreEqual(1, taken);
    Assert.AreEqual((ushort)0, takenId);
    Assert.AreEqual(host, takenBy);
    Assert.IsTrue(_dungeon.IsPartTaken(0));
    Assert.AreEqual(2, _inventory.MonsterPartCount);
    Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);
    Assert.AreEqual(DungeonActionResult.PartTaken, _dungeon.ServerPickupPart(0, host));

    int floor2 = _dungeon.ServerAddPartDrop(MonsterPartKind.WaterCrabShell, 1, 2, pos);
    Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerPickupPart((ushort)floor2, host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));

    int heavyId = _dungeon.ServerAddPartDrop(MonsterPartKind.WardenCrownShard, 7, 2, pos);
    Assert.AreEqual(DungeonActionResult.TooHeavy, _dungeon.ServerPickupPart((ushort)heavyId, host), "1.0 + 10.5 > 10.0");
    Assert.AreEqual(2, _inventory.MonsterPartCount);
    Assert.IsFalse(_dungeon.IsPartTaken((ushort)heavyId));

    int exactId = _dungeon.ServerAddPartDrop(MonsterPartKind.WardenCrownShard, 6, 2, pos);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart((ushort)exactId, host), "1.0 + 9.0 == 10.0 fits.");
    Assert.AreEqual(8, _inventory.MonsterPartCount);
    Assert.AreEqual(10f, _inventory.Weight, 0.0001f);

    int overId = _dungeon.ServerAddPartDrop(MonsterPartKind.StormFeather, 1, 2, pos);
    Assert.AreEqual(DungeonActionResult.TooHeavy, _dungeon.ServerPickupPart((ushort)overId, host));
    Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerExtract(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAscend(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
    Assert.AreEqual(-1, _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 1, 1, pos), "No drops after the run ends.");
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_BossDefeated_SetsFlag_ChangesAltarPrompt_ResetsOnNewRun()
{
    yield return StartHost();
    yield return EnterNight();
    Assert.IsFalse(_dungeon.BossDefeated);
    int defeated = 0; _dungeon.BossDefeatedEvent += () => defeated++;
    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    Assert.AreEqual(1, defeated);
    Assert.IsTrue(_dungeon.BossDefeated);
    Assert.IsFalse(_dungeon.ServerMarkBossDefeated(), "Second call is a no-op.");
    Assert.AreEqual(1, defeated);
    Assert.AreEqual("The royal altar hums, waiting for the royal blade.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, _dungeon.BossDefeated).Text);
    Assert.AreEqual("The royal altar is silent.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, false).Text);

    Assert.IsTrue(_dungeon.ServerEndRun());
    Assert.IsFalse(_dungeon.BossDefeated, "Flag resets with the run.");
    Assert.IsFalse(_dungeon.ServerMarkBossDefeated(), "Not active → false.");
    var unspawnedGo = new GameObject("UnspawnedDungeon7");
    DungeonManager unspawned = unspawnedGo.AddComponent<DungeonManager>();
    Assert.IsFalse(unspawned.ServerMarkBossDefeated());
    Assert.IsFalse(unspawned.ServerAddTestParticipant(7UL));
    Object.Destroy(unspawnedGo);
}
```
```
```csharp
```

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `DungeonWipeTests.cs`** (พอร์ต 47943; harness เหมือน `DungeonManagerHostTests` + helper `StartHostWithLobby(float autoReturnSeconds = 0.2f)` ที่ instantiate `Resources/Network/LobbyManager.prefab` → `lobby.ConfigureServer(autoReturnSeconds)` → `Spawn(true)` → รอ `lobby.BoundCycle == _cycle && lobby.BoundEconomy == _economy && lobby.BoundDungeon == _dungeon` & `lobby.Phase == Lobby` → `lobby.ServerStartRound()`)

```csharp
[UnityTest]
public IEnumerator Host_Wipe_WithoutLobby_SetsGameOverWipe_EndsRun_KeepsNight()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    _inventory.ServerAddRelic(1);
    _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1);
    int wipe = 0; _dungeon.WipeStarted += () => wipe++;
    int ended = 0; _dungeon.RunEnded += () => ended++;
    int leftBehind = 0; _dungeon.PlayerLeftBehind += _ => leftBehind++;
    int gameOverEvents = 0; _economy.GameOverStarted += _ => gameOverEvents++;

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(1, wipe);
    Assert.AreEqual(1, ended);
    Assert.AreEqual(0, leftBehind, "A wipe is not 'left behind'.");
    Assert.AreEqual(1, gameOverEvents);
    Assert.IsTrue(_economy.IsGameOver);
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.IsFalse(_economy.InDungeon);
    Assert.IsFalse(_dungeon.IsActive);
    Assert.AreEqual(0, _dungeon.PlayerCount);
    Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "No lobby: wipe does not advance the night.");
    Assert.AreEqual(1, _cycle.DayNumber);
    Assert.AreEqual(0, _inventory.RelicCount);
    Assert.AreEqual(0, _inventory.MonsterPartCount);
    Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerMarkDead(host));

    Assert.IsTrue(_economy.ServerRestartRun());
    yield return WaitUntil(() => _dungeon.IsActive, 3f);
    Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
    Assert.AreEqual(1, _dungeon.LocalFloor);
    Assert.IsTrue(_economy.InDungeon);
}

[UnityTest]
public IEnumerator Host_Wipe_WithLobby_EntersGameOver_WipeTitle_ReturnsToLobby_StartResetsAll()
{
    yield return StartHostWithLobby(0.2f);
    Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
    Assert.AreEqual(1, _lobby.RoundNumber);
    _cycle.ServerConfigureDayDuration(0.35f);
    yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
    ulong host = _manager.LocalClientId;
    _inventory.ServerAddRelic(1);
    _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1);
    int shown = 0; GameOverReason shownReason = GameOverReason.None;
    _lobby.GameOverShown += r => { shown++; shownReason = r; };
    int wipe = 0; _dungeon.WipeStarted += () => wipe++;
    int ended = 0; _dungeon.RunEnded += () => ended++;

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(1, wipe);
    Assert.AreEqual(1, ended);
    Assert.IsTrue(_economy.IsGameOver);
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
    Assert.AreEqual(1, shown);
    Assert.AreEqual(GameOverReason.Wipe, shownReason);
    Assert.AreEqual(GameOverReason.Wipe, _lobby.GameOverReason);
    Assert.AreEqual("GAME OVER - Party wiped in the dungeon", LobbyRules.FormatGameOverTitle(_lobby.GameOverReason));
    Assert.IsFalse(_dungeon.IsActive);
    Assert.IsFalse(_economy.InDungeon);
    Assert.AreEqual(0, _inventory.RelicCount);
    Assert.AreEqual(0, _inventory.MonsterPartCount);
    Assert.IsTrue(_cycle.IsPaused, "GameOver pauses the clock.");
    AssertSameXZ(LobbyRules.LobbySpawnPosition(0), _agent.LastTeleportPosition, 0.01f);

    yield return WaitUntil(() => _lobby.Phase == LobbyPhase.Lobby, 3f);
    Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
    Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
    Assert.AreEqual(2, _lobby.RoundNumber);
    Assert.IsFalse(_economy.IsGameOver);
    Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
    Assert.AreEqual(40, _economy.Money);
    Assert.AreEqual(1, _cycle.DayNumber);
    Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
    Assert.IsFalse(_cycle.IsPaused);
    Assert.AreEqual(0, _inventory.RelicCount);
    Assert.AreEqual(0, _inventory.MonsterPartCount);
    Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.01f);
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_TwoPlayers_AllDownWipes_ButOneDownOneEscapedAbandonsOnly()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    const ulong syn = 7UL;
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(syn));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(syn));
    Assert.IsFalse(_economy.IsGameOver, "One body + one alive is not a wipe.");
    Assert.IsTrue(_dungeon.IsActive);
    int wipe = 0; _dungeon.WipeStarted += () => wipe++;
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.AreEqual(1, wipe);
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.IsFalse(_dungeon.IsActive);

    Assert.IsTrue(_economy.ServerRestartRun());
    yield return WaitUntil(() => _dungeon.IsActive, 3f);
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(syn));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(syn));
    int leftBehind = 0; _dungeon.PlayerLeftBehind += _ => leftBehind++;
    int wipe2 = 0; _dungeon.WipeStarted += () => wipe2++;
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
    Assert.AreEqual(1, leftBehind);
    Assert.AreEqual(0, wipe2);
    Assert.IsFalse(_economy.IsGameOver);
    Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
    Assert.AreEqual(2, _cycle.DayNumber);
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_TriggerWipe_Validation_Idempotence_AndMessages()
{
    yield return StartHost();
    yield return EnterNight();
    Assert.AreEqual("GAME OVER - The party was wiped in the dungeon", EconomyRules.GameOverMessage(GameOverReason.Wipe));
    Assert.AreEqual("GAME OVER - Party wiped in the dungeon", LobbyRules.FormatGameOverTitle(GameOverReason.Wipe));
    Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", LobbyRules.FormatGameOverTitle(GameOverReason.DebtCeiling));
    Assert.AreEqual("", LobbyRules.FormatGameOverTitle(GameOverReason.None));
    Assert.AreEqual("", EconomyRules.GameOverMessage((GameOverReason)99));

    int events = 0; GameOverReason last = GameOverReason.None;
    _economy.GameOverStarted += r => { events++; last = r; };
    int moneyBefore = _economy.Money;
    Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
    Assert.AreEqual(1, events);
    Assert.AreEqual(GameOverReason.Wipe, last);
    Assert.IsTrue(_economy.IsGameOver);
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.AreEqual(moneyBefore, _economy.Money, "Wipe does not touch money.");
    Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerTriggerWipe());
    Assert.AreEqual(1, events, "Idempotent: no second event.");
    Assert.IsTrue(_dungeon.IsActive, "Triggering game over directly does not end the run by itself; LobbyManager or the dungeon does.");

    var go = new GameObject("UnspawnedEconomy7");
    EconomyManager unspawned = go.AddComponent<EconomyManager>();
    Assert.AreEqual(EconomyActionResult.NotServer, unspawned.ServerTriggerWipe());
    Object.Destroy(go);
}
```

- [ ] **Step 3: เขียนเทสต์เดิมที่แก้ — `DungeonManagerHostTests.cs`**

แทนที่ method `Host_MarkDead_EndsNightWhenAllOut_AndTeleportsHome` ทั้งก้อน (บรรทัดที่ประกาศ `[UnityTest] public IEnumerator Host_MarkDead_EndsNightWhenAllOut_AndTeleportsHome()` ถึงปีกกาปิดของ method) ด้วย:

```csharp
[UnityTest]
public IEnumerator Host_MarkDead_SoloPlayer_BecomesBody_AndWipes()
{
    yield return StartHost();
    ulong host = _manager.LocalClientId;
    yield return EnterNight();
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.AreEqual(3, _dungeon.LocalFloor);
    int ended = 0;
    _dungeon.RunEnded += () => ended++;

    Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerMarkDead(987));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(host));
    Assert.IsTrue(_economy.IsGameOver, "Solo death is an automatic wipe.");
    Assert.AreEqual(GameOverReason.Wipe, _economy.GameOverReason);
    Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "Without a lobby the night does not advance.");
    Assert.IsFalse(_dungeon.IsActive);
    Assert.IsFalse(_economy.InDungeon);
    Assert.AreEqual(1, ended);
    Assert.AreEqual(0, _dungeon.PlayerCount);
    AssertSameXZ(PlayerSlots.SpawnPosition(0), _agent.LastTeleportPosition, 0.01f);
    Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerMarkDead(host));
}
```

- [ ] **Step 4: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonBodyReviveTests -o TestResults/p7-body-fail.xml`
Expected: FAIL — compile error (`ServerPickupBody`, `Body`, ฯลฯ ไม่มี)

- [ ] **Step 5: แก้โค้ดตาม Interfaces (Task 3 เท่านั้น — ห้ามอ้าง `PlayerCombat`/`MonsterDirector`/`CombatHud`)**

Implement `DungeonTypes.cs`/`DungeonRules.cs` ที่เหลือ (ถ้ามี), `DungeonManager.cs`, `EconomyTypes.cs`, `EconomyRules.cs`, `EconomyManager.cs`, `LobbyRules.cs` ตาม Interfaces; `DungeonManager.ServerReviveCarriedBody` teleports revived player ไป `DungeonRules.ReviveSpawnPosition(DungeonGenerator.GenerateFloor(_runSeed.Value, 1))` yaw `DungeonRules.ReviveSpawnYaw`; `TryFinishRun`/`HandleWipe` ตาม อัลกอริทึม; ระวัง re-entrancy: `HandleWipe` ตั้ง `_wiping = true` ก่อน `WipeStarted`/`ServerTriggerWipe` และ `_finishing` ไม่ต้องใช้กับ HandleWipe (ใช้ `_wiping` กันซ้ำ) — แต่ `TryFinishRun` ต้องกัน `ServerTriggerWipe → Lobby → ServerEndRun` ระหว่าง `_finishing` เดิม: ใน `HandleWipe` ไม่ได้แก้ `_finishing`; `ServerEndRun` ทำงานได้ระหว่าง `TryFinishRun`; หลัง HandleWipe return ให้ `TryFinishRun` return ทันที; `LobbyManager.ServerStartRound` ใน Task 3 **ยังไม่**แตะ (Task 4 ค่อยเพิ่ม combat reset)

- [ ] **Step 6: รันเทสต์เพื่อยืนยันผ่าน + เทสต์เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonBodyReviveTests -o TestResults/p7-body-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonWipeTests -o TestResults/p7-wipe-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonManagerHostTests -o TestResults/p7-dungeon-manager-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonHudTests -o TestResults/p7-dungeon-hud-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonRulesTests -o TestResults/p7-dungeon-rules-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.EconomyManagerTaxTests -o TestResults/p7-economy-tax-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyRulesTests -o TestResults/p7-lobby-rules-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyManagerHostTests -o TestResults/p7-lobby-manager-pass.xml`
Expected: PASS ทุกชุด (ใหม่ 7 + 4; เดิมไม่พัง)

- [ ] **Step 7: Commit** — ข้าม (ไม่มี git)

---

### Task 4: `PlayerCombat` (HP/downed/carry/ revive ปฏิทิน owner) + `FirstPersonController.SpeedMultiplier` + `DungeonBodyView` + rebuild `NetworkPlayer.prefab` + ต่อ `DungeonManager`/`LobbyManager` ให้รีเซ็ต/ชุบ HP

**Files:**
- Create: `Assets/Scripts/Combat/PlayerCombat.cs`, `Assets/Scripts/Combat/DungeonBodyView.cs`
- Modify: `Assets/Scripts/Player/FirstPersonController.cs`, `Assets/Editor/NetworkPlayerPrefabBuilder.cs`, `Assets/Scripts/Dungeon/DungeonManager.cs` (เพิ่มบรรทัดเรียก `PlayerCombat`), `Assets/Scripts/Lobby/LobbyManager.cs` (เพิ่ม `ServerResetHp`)
- Generated: `Assets/Resources/Network/NetworkPlayer.prefab` (rebuild)
- Test: `Assets/Tests/PlayMode/PlayerCombatTests.cs` (พอร์ต 47944)

**Interfaces:**
- Consumes: Task 1 (`CombatRules`, `DungeonPromptKind`, `DungeonPlayerEntry.NoCarrier`), Task 2, Task 3 (`DungeonManager.ServerMarkDead/ServerReviveCarriedBody/ServerPickupBody/ServerDropBody/RequestDropBody/IsCarryingBody/TryGetCarriedBody/TryGetPlayer/LocalPlayerStatus/BoundDungeon`), `DungeonAgent`/`FirstPersonController`/`NetworkPlayer` เดิม, `DungeonInteractor` pattern (`IsOwner`, `EnableActions/DisableActions`, `EnsureManager`)
- Produces:
  - `FirstPersonController`: `public float SpeedMultiplier { get; set; }` (default 1; setter clamp 0.1..2; `UpdateMovement`: `float targetSpeed = (sprinting ? sprintSpeed : walkSpeed) * _speedMultiplier;`)
  - `DungeonBodyView` (`MonoBehaviour`): `[SerializeField] private NetworkObject ownerNetworkObject;` `public ulong ClientId` (override ถ้าถูกตั้งด้วย `ConfigureOwner`, ไม่งั้น `ownerNetworkObject != null ? ownerNetworkObject.OwnerClientId : 0UL`); `public bool IsPickupActive => _collider != null && _collider.enabled;` `public void ConfigureOwner(ulong clientId)`; `Awake`: cache `BoxCollider _collider` + ปิด collider; `Update`: หา spawned `DungeonManager` (cache) → `active = manager != null && manager.IsActive && manager.TryGetPlayer(ClientId, out e) && e.Status == Body && e.CarrierClientId == DungeonPlayerEntry.NoCarrier` → `SetPickupActive(active)` (เปลี่ยน `_collider.enabled` เฉพาะเมื่อต่าง; ตอนเปิด → `foreach (CharacterController cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None)) if (cc != null && cc.enabled) Physics.IgnoreCollision(cc, _collider, true);`)
  - `PlayerCombat` (`NetworkBehaviour`, `[RequireComponent(typeof(NetworkObject))]` บน prefab `NetworkPlayer`):
    - `[SerializeField] private Camera playerCamera;` `NetworkVariable<float> _hp` initial `CombatRules.StartingHp` (Everyone/Server)
    - Properties: `Hp`, `MaxHp => CombatRules.MaxHp`, `IsDownedLocal`, `IsCarryingBodyLocal`, `CarriedBodyClientIdLocal` (default `NoCarrier`), `LastAttackTime`, `BoundDungeon`, `CameraTransform` (`_playerCamera != null ? _playerCamera.transform : transform`)
    - Events (server): `event Action<ulong, float, float> DamageTaken` (clientId, amountDealt, hpAfter); `event Action<ulong> Died`; `event Action<ulong> Revived`
    - `OnNetworkSpawn`: `if (IsServer) _hp.Value = CombatRules.StartingHp;` `if (IsOwner) EnableActions();` (component ไม่ปิด `enabled` — Update เช็ค `!IsSpawned || !IsOwner` return)
    - `OnDisable`/`OnDestroy`: DisableActions + dispose input actions (`_attackAction` (R ถูกเลิกใช้แล้ว — วางร่างด้วย E ที่ DungeonInteractor) จะเพิ่มใน Task 5 — โครงสร้าง action สร้างใน `Awake`: `_dropBodyAction = new InputAction("DropBody", InputActionType.Button, "<Keyboard>/r");` — Task 5 เพิ่ม `_attackAction`)
    - `Awake`: cache `_fpc = GetComponent<FirstPersonController>()`, `_playerCamera = playerCamera != null ? playerCamera : GetComponentInChildren<Camera>(true)`
    - `public float ServerApplyDamage(float amount)`: `!IsSpawned || !IsServer || amount <= 0f → 0f`; `_hp.Value <= 0f → 0f`; `before = _hp.Value; _hp.Value = Max(0, before - amount); dealt = before - _hp.Value; DamageTaken?.Invoke(OwnerClientId, dealt, _hp.Value); if (_hp.Value <= 0f) { Died?.Invoke(OwnerClientId); DungeonManager d = EnsureDungeon(); if (d != null) d.ServerMarkDead(OwnerClientId); } return dealt;`
    - `public bool ServerRevive(float hp = CombatRules.ReviveHp)`: server/spawned; `_hp.Value = Clamp(hp, 1f, MaxHp); Revived?.Invoke(OwnerClientId); return true;`
    - `public bool ServerResetHp()`: server/spawned; `_hp.Value = CombatRules.MaxHp; return true;`
    - `public void RequestDropBody()`: `!IsSpawned || !IsOwner → return; EnsureDungeon(); if (_dungeon != null && _dungeon.IsSpawned) _dungeon.RequestDropBody();`
    - `Update()` (owner only): EnsureDungeon; อ่าน `status = _dungeon != null && _dungeon.IsSpawned ? _dungeon.LocalPlayerStatus : None`; `downed = status == Body`; `carrying = _dungeon != null && _dungeon.TryGetCarriedBody(localId, out ulong bodyId)`; ตั้ง `IsDownedLocal = downed`, `IsCarryingBodyLocal = carrying`, `CarriedBodyClientIdLocal = carrying ? bodyId : NoCarrier`; ถ้า downed: (a) ถ้า `_fpc != null && _fpc.enabled` → `_fpc.enabled = false;` (b) ถ้า `_dungeon.TryGetPlayer(localId, out entry) && entry.CarrierClientId != NoCarrier` → `FollowCarrier(entry.CarrierClientId)`; ไม่งั้น (alive): ถ้า `_fpc != null && !_fpc.enabled` → `_fpc.enabled = true; if (_wasDowned && Cursor.lockState != CursorLockMode.Locked) _fpc.LockCursor();`; ถ้า `_fpc != null && _fpc.enabled` → `_fpc.SpeedMultiplier = carrying ? CombatRules.CarrySpeedMultiplier : 1f;`; `_wasDowned = downed`; input: `if (_fpc != null && _fpc.IsCursorLocked && !downed && _dropBodyAction != null && _dropBodyAction.WasPressedThisFrame() && carrying) RequestDropBody();`
    - `FollowCarrier(ulong carrierClientId)`: หา `NetworkManager.ConnectedClients[carrierClientId].PlayerObject`; ถ้า null → return; `Transform carrier = client.PlayerObject.transform; Vector3 target = carrier.position - carrier.forward * CombatRules.BodyFollowDistance; target.y = carrier.position.y;` ตั้ง `transform.rotation = Quaternion.Euler(0f, carrier.eulerAngles.y, 0f);` + `SetPositionKeepingController(target)` (ปิด `CharacterController` ถ้าเปิด → `transform.position = target; Physics.SyncTransforms();` → เปิดกลับ)
    - `EnsureDungeon()`: ค้น `FindObjectsByType<DungeonManager>` ที่ `IsSpawned && NetworkManager == NetworkManager` (cache; pattern เดียวกับ `DungeonInteractor.EnsureManager`)
  - `DungeonManager` เพิ่ม (Task 4): helper `private PlayerCombat GetPlayerCombat(ulong clientId, out GameObject playerObject)`? ใช้ `TryGetPlayerObject(ulong clientId, out GameObject playerObject)`: `NetworkManager.ConnectedClients.TryGetValue(clientId, out c) && c.PlayerObject != null`; (1) `ServerReviveCarriedBody` สำเร็จ → ถ้า `TryGetPlayerObject(bodyId, out GameObject obj)` → `PlayerCombat combat = obj.GetComponent<PlayerCombat>(); if (combat != null) combat.ServerRevive();`; (2) `ServerStartRun` หลัง `_isActive.Value = true` → วน `_players`: `TryGetPlayerObject` → `combat?.ServerResetHp()`; (3) `ResetConnectedPlayersForWipe`: หลัง `inventory.ServerResetForNewRound()` → `PlayerCombat combat = obj.GetComponent<PlayerCombat>(); if (combat != null && combat.IsSpawned) { combat.ServerResetHp(); }`
  - `LobbyManager.ServerStartRound` loop: หลัง `inventory.ServerResetForNewRound()` → `PlayerCombat combat = client.PlayerObject.GetComponent<PlayerCombat>(); if (combat != null && combat.IsSpawned) combat.ServerResetHp();`
  - `NetworkPlayerPrefabBuilder.Build()`: แทรกหลัง block `dungeonInteractorSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน `camGo.SetActive(false);`:
    ```csharp
    PlayerCombat combat = root.AddComponent<PlayerCombat>();
    var combatSo = new SerializedObject(combat);
    combatSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
    combatSo.ApplyModifiedPropertiesWithoutUndo();

    var bodyPickupGo = new GameObject("BodyPickup");
    bodyPickupGo.transform.SetParent(root.transform, false);
    BoxCollider bodyPickupBox = bodyPickupGo.AddComponent<BoxCollider>();
    bodyPickupBox.center = new Vector3(0f, 0.35f, 0f);
    bodyPickupBox.size = new Vector3(1.0f, 0.7f, 1.6f);
    bodyPickupBox.isTrigger = false;
    DungeonBodyView bodyView = bodyPickupGo.AddComponent<DungeonBodyView>();
    var bodyViewSo = new SerializedObject(bodyView);
    bodyViewSo.FindProperty("ownerNetworkObject").objectReferenceValue = root.GetComponent<NetworkObject>();
    bodyViewSo.ApplyModifiedPropertiesWithoutUndo();
    ```
    (บรรทัดเดิมทุกบรรทัดคงไว้; ชื่อ field ใน `DungeonBodyView` ต้องเป็น `ownerNetworkObject` ตรงตัว)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `PlayerCombatTests.cs`**

harness = `DungeonManagerHostTests`-style (player prefab + cycle + economy + dungeon; พอร์ต **47944**; `EnterNight()` เหมือนเดิม; helper `PlacePlayer(Vector3 pos, float yaw = 0f)` ตั้ง `_player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); Physics.SyncTransforms();`)

```csharp
[Test]
public void Prefab_HasPlayerCombat_AndBodyPickupView()
{
    GameObject prefab = Resources.Load<GameObject>("Network/NetworkPlayer");
    Assert.IsNotNull(prefab);
    Assert.IsNotNull(prefab.GetComponent<PlayerCombat>(), "NetworkPlayer needs PlayerCombat.");
    Transform pickup = prefab.transform.Find("BodyPickup");
    Assert.IsNotNull(pickup, "NetworkPlayer needs a BodyPickup child.");
    BoxCollider box = pickup.GetComponent<BoxCollider>();
    Assert.IsNotNull(box);
    Assert.IsFalse(box.isTrigger, "DungeonInteractor ignores triggers.");
    DungeonBodyView view = pickup.GetComponent<DungeonBodyView>();
    Assert.IsNotNull(view);
    Assert.IsNotNull(SerializedOwner(view));

    var go = new GameObject("UnspawnedCombat");
    PlayerCombat unspawned = go.AddComponent<PlayerCombat>();
    Assert.AreEqual(CombatRules.StartingHp, unspawned.Hp, 0.001f);
    Assert.AreEqual(CombatRules.MaxHp, unspawned.MaxHp, 0.001f);
    Assert.AreEqual(0f, unspawned.ServerApplyDamage(10f), 0.0001f);
    Assert.IsFalse(unspawned.ServerRevive());
    Assert.IsFalse(unspawned.ServerResetHp());
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, unspawned.CarriedBodyClientIdLocal);
    Object.Destroy(go);
}

private static NetworkObject SerializedOwner(DungeonBodyView view)
{
    FieldInfo field = typeof(DungeonBodyView).GetField("ownerNetworkObject", BindingFlags.Instance | BindingFlags.NonPublic);
    Assert.IsNotNull(field);
    return (NetworkObject)field.GetValue(view);
}
```
> ถ้าใช้ง่ายกว่า: assert `view.ClientId == 0UL` บน prefab asset (OwnerClientId ของ prefab = 0) และไม่ต้อง reflect — อย่างใดอย่างหนึ่ง (เลือก reflect ตามด้านบนหรือ `Assert.AreEqual(0UL, view.ClientId)`)

```csharp
[UnityTest]
public IEnumerator Host_Spawn_HpIsFull_AndDamageReduces_AtZeroCallsServerMarkDead()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    Assert.IsNotNull(combat);
    Assert.AreEqual(100f, combat.Hp, 0.001f);
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL), "A teammate keeps the run alive after the host drops.");

    var events = new List<(ulong id, float amount, float after)>();
    int died = 0; ulong diedId = ulong.MaxValue;
    combat.DamageTaken += (id, amount, after) => events.Add((id, amount, after));
    combat.Died += id => { died++; diedId = id; };

    Assert.AreEqual(25f, combat.ServerApplyDamage(25f), 0.0001f);
    Assert.AreEqual(75f, combat.Hp, 0.0001f);
    Assert.AreEqual(1, events.Count);
    Assert.AreEqual(host, events[0].id);
    Assert.AreEqual(25f, events[0].amount, 0.0001f);
    Assert.AreEqual(75f, events[0].after, 0.0001f);
    Assert.AreEqual(0f, combat.ServerApplyDamage(0f), 0.0001f);
    Assert.AreEqual(0f, combat.ServerApplyDamage(-5f), 0.0001f);
    Assert.AreEqual(75f, combat.Hp, 0.0001f);

    Assert.AreEqual(75f, combat.ServerApplyDamage(500f), 0.0001f);
    Assert.AreEqual(0f, combat.Hp, 0.0001f);
    Assert.AreEqual(1, died);
    Assert.AreEqual(host, diedId);
    Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);
    Assert.IsTrue(_dungeon.IsActive, "The teammate is still alive.");
    Assert.AreEqual(0f, combat.ServerApplyDamage(10f), 0.0001f, "Already down.");
    Assert.AreEqual(1, died);
    Assert.AreEqual(2, events.Count);
}

[UnityTest]
public IEnumerator Host_ReviveAndReset_WorkServerOnly()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
    Assert.AreEqual(100f, combat.ServerApplyDamage(500f), 0.0001f);
    Assert.AreEqual(0f, combat.Hp, 0.0001f);
    Assert.AreEqual(DungeonPlayerStatus.Body, _dungeon.LocalPlayerStatus);

    // Synthetic player 7 (alive) picks up the host's body and carries it to the shrine.
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(host, 7UL));
    int revived = 0; ulong revivedId = ulong.MaxValue;
    combat.Revived += id => { revived++; revivedId = id; };
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(7UL));
    Assert.AreEqual(1, revived);
    Assert.AreEqual(host, revivedId);
    Assert.AreEqual(50f, combat.Hp, 0.001f, "Revive restores 50 HP.");
    Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
    Vector3 revive = DungeonRules.ReviveSpawnPosition(DungeonGenerator.GenerateFloor(_dungeon.RunSeed, 1));
    yield return WaitUntil(() => FlatDistance(_player.transform.position, revive) < 0.1f, 3f);
    Assert.AreEqual(DungeonRules.ReviveSpawnYaw, _player.transform.eulerAngles.y, 0.5f);

    Assert.IsTrue(combat.ServerRevive());
    Assert.AreEqual(50f, combat.Hp, 0.001f);
    Assert.IsTrue(combat.ServerRevive(999f));
    Assert.AreEqual(100f, combat.Hp, 0.001f);
    Assert.AreEqual(100f, combat.ServerApplyDamage(30f), 0.0001f);
    Assert.IsTrue(combat.ServerResetHp());
    Assert.AreEqual(100f, combat.Hp, 0.001f);
}

[UnityTest]
public IEnumerator Host_DownedOwnerView_DisablesFpc_FollowsCarrier_AndRestoresOnRevive()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    FirstPersonController fpc = _player.GetComponent<FirstPersonController>();
    DungeonBodyView bodyView = _player.GetComponentInChildren<DungeonBodyView>(true);
    BoxCollider bodyBox = bodyView.GetComponent<BoxCollider>();
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
    Assert.IsTrue(_dungeon.ServerAddTestParticipant(8UL));

    // Carrying a body: slow + hint state on the owner.
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, host));
    yield return null;
    Assert.IsTrue(combat.IsCarryingBodyLocal);
    Assert.AreEqual(7UL, combat.CarriedBodyClientIdLocal);
    Assert.IsFalse(combat.IsDownedLocal);
    Assert.AreEqual(CombatRules.CarrySpeedMultiplier, fpc.SpeedMultiplier, 0.001f);
    combat.RequestDropBody();
    yield return WaitUntil(() => !_dungeon.IsCarryingBody(host), 3f);
    yield return null;
    Assert.IsFalse(combat.IsCarryingBodyLocal);
    Assert.AreEqual(DungeonPlayerEntry.NoCarrier, combat.CarriedBodyClientIdLocal);
    Assert.AreEqual(1f, fpc.SpeedMultiplier, 0.001f);

    // Downed: first-person controls disable and the pickup collider opens for teammates.
    Assert.AreEqual(100f, combat.ServerApplyDamage(500f), 0.0001f);
    yield return null;
    yield return null;
    Assert.IsTrue(combat.IsDownedLocal);
    Assert.IsFalse(fpc.enabled, "Downed players cannot walk or look.");
    Assert.IsTrue(bodyView.IsPickupActive);
    Assert.IsTrue(bodyBox.enabled);

    // Picked up by 7: collider closes; revived by 7: controls come back.
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(host, 7UL));
    yield return null;
    yield return null;
    Assert.IsFalse(bodyView.IsPickupActive);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(7UL));
    yield return null;
    yield return null;
    Assert.IsFalse(combat.IsDownedLocal);
    Assert.IsTrue(fpc.enabled, "Revived players regain controls.");
    Assert.IsTrue(fpc.IsCursorLocked);
    Assert.AreEqual(1f, fpc.SpeedMultiplier, 0.001f);
    Assert.IsFalse(bodyView.IsPickupActive);
}
```
(ไฟล์เทสต์ต้องมี `using System.Reflection; using System.Collections.Generic;` ตามใช้)

- [ ] **Step 2: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerCombatTests -o TestResults/p7-player-combat-fail.xml`
Expected: FAIL — compile error (missing `PlayerCombat`, `DungeonBodyView`, `SpeedMultiplier`)

- [ ] **Step 3: สร้าง `PlayerCombat.cs`, `DungeonBodyView.cs` + แก้ `FirstPersonController.cs`, `DungeonManager.cs`, `LobbyManager.cs`, `NetworkPlayerPrefabBuilder.cs`**

ตาม Interfaces (Task 4 **ห้ามอ้าง `MonsterDirector`/`CombatHud`** — `_attackAction`/`TryAttack`/`EnsureHud` อยู่ใน Task 5/6); `FirstPersonController.UpdateMovement`: `float targetSpeed = (sprinting ? sprintSpeed : walkSpeed) * _speedMultiplier;` (เพิ่ม field `private float _speedMultiplier = 1f;` + property `SpeedMultiplier { get => _speedMultiplier; set => _speedMultiplier = Mathf.Clamp(value, 0.1f, 2f); }`) — ห้ามแก้พฤติกรรมอื่นของ FPC

- [ ] **Step 4: rebuild `NetworkPlayer.prefab` (ตรวจ Editor ว่างก่อน)**

ตรวจ `unity status` → เรียกเมนู **ChromaDemo > Network > Rebuild Network Player Prefab** (หรือ `unity command`) → `Assets/Resources/Network/NetworkPlayer.prefab` มี `PlayerCombat` + ลูก `BodyPickup` (`BoxCollider` + `DungeonBodyView`) และ component เดิมครบ (`DungeonAgent`, `DungeonInteractor`, `PlayerInventory`, `NetworkPlayer`, `FirstPersonController` ฯลฯ)

- [ ] **Step 5: รันเทสต์เพื่อยืนยันผ่าน + เทสต์เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerCombatTests -o TestResults/p7-player-combat-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonBodyReviveTests -o TestResults/p7-body-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonWipeTests -o TestResults/p7-wipe-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonManagerHostTests -o TestResults/p7-dungeon-manager-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonHudTests -o TestResults/p7-dungeon-hud-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.FirstPersonControllerPlayModeTests -o TestResults/p7-fpc-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerStaminaMovementTests -o TestResults/p7-stamina-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyManagerHostTests -o TestResults/p7-lobby-manager-pass2.xml`
Expected: PASS ทุกชุด (ใหม่ 4 + เดิมไม่พัง)

- [ ] **Step 6: Commit** — ข้าม (ไม่มี git)

---

### Task 5: มอน — `MonsterAgent` + `MonsterDirector` + `MonsterPrefabBuilder` + `DungeonManagerPrefabBuilder` (เพิ่ม `MonsterDirector`) + ต่อ `PlayerCombat` (LMB ตีเบา) + rebuild prefabs

**Files:**
- Create: `Assets/Scripts/Combat/MonsterAgent.cs`, `Assets/Scripts/Combat/MonsterDirector.cs`, `Assets/Editor/MonsterPrefabBuilder.cs`
- Modify: `Assets/Scripts/Combat/PlayerCombat.cs` (เพิ่ม `_attackAction`, `TryAttack`, `RequestAttackServerRpc`, `EnsureMonsters`, `BoundMonsters`), `Assets/Editor/DungeonManagerPrefabBuilder.cs` (เพิ่ม `MonsterDirector`)
- Generated: `Assets/Materials/Monsters/M_*.mat` (5), `Assets/Resources/Network/Monsters/Monster_*.prefab` (4), `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab`, `Assets/Resources/Network/DungeonManager.prefab` (rebuild)
- Test: `Assets/Tests/PlayMode/MonsterDirectorTests.cs` (พอร์ต 47945)

**Interfaces:**
- Consumes: Task 1 (`MonsterDatabase.ForKind`, `MonsterRules.*`, `MonsterDefinition`), Task 2 (`PlayerInventory.ServerDrainMana`), Task 3 (`DungeonManager.ServerAddPartDrop/ServerMarkBossDefeated/RunSeed/BoundEconomy?`, `TryGetPlayer`), Task 4 (`PlayerCombat.ServerApplyDamage/Hp`, `DungeonPartView`? — `DungeonPartView` อยู่ใน Task 6 แต่ **`DungeonPartEntry` อยู่ใน Task 1** ✓; `MonsterPrefabBuilder` สร้าง `MonsterPartPickup.prefab` ที่มี `DungeonPartView` — ถ้า `DungeonPartView` ยังไม่มีใน Task 5 ให้ย้ายการสร้าง `MonsterPartPickup.prefab` ไป Task 6 หรือสร้าง `DungeonPartView.cs` เล็ก ๆ ใน Task 5 **เลือก: สร้าง `Assets/Scripts/Combat/DungeonPartView.cs` ใน Task 5** (โค้ด 20 บรรทัด) แล้ว Task 6 แค่ใช้/ต่อ RunView/Interactor)
- Produces:
  - `DungeonPartView` (`MonoBehaviour`): `[SerializeField] private ushort dropId; [SerializeField] private MonsterPartKind partKind; [SerializeField] private int count;` `public ushort DropId`, `public MonsterPartKind PartKind`, `public int Count`, `public void Configure(int dropId, MonsterPartKind kind, int count)` (clamp dropId 0..65535, count ≥ 0)
  - `MonsterAgent` (`NetworkBehaviour`, `[RequireComponent(typeof(NetworkObject))]`):
    - `[SerializeField] private MonsterKind kind = MonsterKind.None;`
    - NetworkVariables (Everyone/Server): `float _hp` (0), `float _maxHp` (0), `int _level` (1), `int _floor` (1), `int _monsterId` (-1), `MonsterAiState _state` (Patrol)
    - Properties: `Kind`, `MonsterId`, `Level`, `Floor`, `Hp`, `MaxHp`, `State`, `IsAlive => !_dead && _hp.Value > 0f`, `SpawnPosition`, `PatrolPoint`, `TargetClientId` (`ulong`, ไม่มีเป้า = `DungeonPlayerEntry.NoCarrier`), `IsWindingUp`
    - Events (server): `event Action<MonsterAgent, ulong, float, float> Damaged` (monster, attackerClientId, amountDealt, hpAfter); `event Action<MonsterAgent, ulong> Died` (monster, killerClientId); `event Action<MonsterAgent, MonsterSkillKind, ulong> AttackStarted` (monster, skill, targetClientId); `event Action<MonsterAgent, MonsterSkillKind, ulong, float> AttackHit` (monster, skill, targetClientId, damage)
    - `public void ConfigureServer(int monsterId, int level, int floor, Vector3 spawnPosition, Vector3 patrolPoint, MonsterDirector director)` — ตั้ง NetworkVariables + `_spawnPosition/_patrolPoint/_director`, `_dead=false`, `_attackTimer=0`, `_windupActive=false`, `_targetClientId=NoCarrier`, `_patrolToPatrolPoint=true`, `transform.position=spawnPosition`, `transform.rotation=Quaternion.identity`
    - `Update`: `if (!IsSpawned || !IsServer) return; float dt = Time.deltaTime; if (dt > 0f) ServerTick(dt);`
    - `public void ServerTick(float dt)` (อัลกอริทึม ตามด้านล่าง)
    - `public bool ServerApplyDamage(float amount, ulong attackerClientId)` — คืน `true` ถ้าตาย
    - `private void ServerDie(ulong killerClientId)`
  - `MonsterDirector` (`NetworkBehaviour`, `[RequireComponent(typeof(NetworkObject))]` อยู่บน prefab `DungeonManager`):
    - Properties: `public DungeonManager BoundDungeon => _dungeon;` `public int MonsterCount => _monsters.Count;` `public int AliveCount` (นับ `m != null && m.IsAlive`), `public GameObject GetMonsterObject(int index)`? → `public MonsterAgent GetMonster(int index)` (นอกช่วง → null), `public MonsterAgent FindMonster(int monsterId)`
    - Events (server): `event Action<ushort, MonsterKind, int, ulong, Vector3> MonsterDied` (monsterId, kind, floor, killerClientId, position); `event Action<ulong, bool> AttackPerformed` (attackerClientId, hit)
    - `OnNetworkSpawn`: `if (!IsServer) return; _dungeon = GetComponent<DungeonManager>(); if (_dungeon != null) { _dungeon.RunStarted += HandleRunStarted; _dungeon.RunEnded += HandleRunEnded; }` `OnNetworkDespawn`: unsubscribe + `DespawnAll()`
    - `Update`: `if (!IsSpawned || !IsServer) return; if (_dungeon == null) _dungeon = GetComponent<DungeonManager>(); if (_dungeon == null || !_dungeon.IsActive) { if (_monsters.Count > 0) DespawnAll(); _spawnedForRun = false; return; } if (!_spawnedForRun || _spawnRunDay != _dungeon.RunDay || _spawnRunSeed != _dungeon.RunSeed) TrySpawnForActiveRun();`
    - `public bool TrySpawnForActiveRun()` (อัลกอริทึม ตามด้านล่าง)
    - `public void DespawnAll()`
    - `public AttackResult ServerMeleeAttack(ulong attackerClientId, Vector3 aimDirection)` (อัลกอริทึม ตามด้านล่าง)
    - `public void HandleMonsterDied(MonsterAgent agent, ulong killerClientId, int floor, Vector3 deathPosition)`
  - `PlayerCombat` เพิ่ม (Task 5): `[SerializeField]` เดิม; input action `_attackAction = new InputAction("CombatAttack", InputActionType.Button, "<Mouse>/leftButton")` (สร้างใน Awake, enable/disable พร้อม `_dropBodyAction`, dispose ใน `OnDestroy`); `public MonsterDirector BoundMonsters`; `private MonsterDirector EnsureMonsters()` (หา `FindObjectsByType<MonsterDirector>` ที่ `IsSpawned && NetworkManager == NetworkManager`); `public bool TryAttack()`; `[ServerRpc] private void RequestAttackServerRpc(Vector3 aimDirection)` → `MonsterDirector d = EnsureMonsters(); if (d != null) d.ServerMeleeAttack(OwnerClientId, aimDirection);`; ใน owner `Update` (หลัง downed/carry state): `if (_fpc != null && _fpc.IsCursorLocked && !downed && !carrying && _attackAction != null && _attackAction.WasPressedThisFrame()) TryAttack();`; `public float LastAttackTime => _lastAttackTime;`
  - `MonsterPrefabBuilder` (`ChromaDemo.EditorTools`): `public const string MonstersDir = "Assets/Resources/Network/Monsters"; public const string MaterialsDir = "Assets/Materials/Monsters"; public const string PartPickupPath = "Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab"; public static string PrefabPathFor(MonsterKind kind)` (`MonstersDir + "/" + MonsterRules.MonsterPrefabNameFor(kind) + ".prefab"`); `[MenuItem("ChromaDemo/Combat/Rebuild Monster Prefabs")] public static void RebuildFromMenu() => BuildAll();` `public static void BuildAll()`; `public static GameObject BuildMonster(MonsterKind kind)`; `public static GameObject BuildPartPickup()`
  - `DungeonManagerPrefabBuilder.Build()`: หลัง `dungeonSo.ApplyModifiedPropertiesWithoutUndo();` เพิ่ม `root.AddComponent<MonsterDirector>();` (ก่อน save prefab)

- ** อัลกอริทึม ที่ pin (สำหรับ implementer):**
  - **`MonsterAgent.ServerTick(float dt)`:**
    ```
    if (!IsSpawned || !IsServer || _dead || dt <= 0f) return;
    MonsterDefinition def = MonsterDatabase.ForKind(kind);
    if (def == null) return;
    DungeonManager dungeon = _director != null ? _director.BoundDungeon : null;
    if (dungeon == null || !dungeon.IsActive) return;
    _attackTimer = Mathf.Max(0f, _attackTimer - dt);
    if (_windupActive)
    {
        _state.Value = MonsterAiState.Attack;
        _windupTimer -= dt;
        if (_windupTimer <= 0f)
        {
            _windupActive = false;
            _attackTimer = def.AttackIntervalSeconds;
            MonsterSkillKind skill = _pendingSkill;
            _pendingSkill = MonsterSkillKind.None;
            ResolveAttack(def, dungeon, skill); // หลังบรรทัดนี้ห้ามแตะ this/transform/NetworkVariable (อาจถูก despawn จาก wipe)
        }
        return;
    }
    ulong target = PickTarget(def, dungeon);
    _targetClientId = target;
    if (target != DungeonPlayerEntry.NoCarrier && TryGetTargetPosition(target, dungeon, out Vector3 targetPos))
    {
        float dist = MonsterRules.HorizontalDistance(transform.position, targetPos);
        FaceTowards(targetPos);
        _state.Value = MonsterAiState.Attack; // ตั้งก่อน; ถ้าไม่ถึงระยะจะเปลี่ยนเป็น Chase ข้างล่าง
        if (dist <= MonsterRules.AttackTriggerRange(def) && _attackTimer <= 0f)
        {
            MonsterSkillKind skill = MonsterRules.ChooseSkill(def, dist);
            if (skill != MonsterSkillKind.None)
            {
                _windupActive = true;
                _windupTimer = def.WindupSeconds;
                _pendingSkill = skill;
                AttackStarted?.Invoke(this, skill, target); // ตั้ง _state=Attack ไว้แล้ว
                return;
            }
        }
        if (dist <= MonsterRules.AttackTriggerRange(def)) { _state.Value = MonsterAiState.Attack; return; } // รอ cooldown อยู่กับที่
        _state.Value = MonsterAiState.Chase;
        MoveTowards(targetPos, def.MoveSpeed, dt, def.LeashRange);
        return;
    }
    // ไม่มีเป้า: Return → Patrol (ping-pong ระหว่าง _spawnPosition กับ _patrolPoint)
    if (MonsterRules.HorizontalDistance(transform.position, _spawnPosition) > 0.15f)
    {
        _state.Value = MonsterAiState.Return;
        MoveTowards(_spawnPosition, def.MoveSpeed, dt, def.LeashRange);
        if (MonsterRules.HorizontalDistance(transform.position, _spawnPosition) <= 0.15f)
        {
            transform.position = _spawnPosition;
            _patrolToPatrolPoint = true;
        }
        return;
    }
    _state.Value = MonsterAiState.Patrol;
    Vector3 dest = _patrolToPatrolPoint ? _patrolPoint : _spawnPosition;
    if (MonsterRules.HorizontalDistance(transform.position, dest) <= 0.15f)
    {
        _patrolToPatrolPoint = !_patrolToPatrolPoint;
        dest = _patrolToPatrolPoint ? _patrolPoint : _spawnPosition;
    }
    MoveTowards(dest, def.MoveSpeed * MonsterRules.PatrolSpeedFactor, dt, def.LeashRange);
    ```
    - `PickTarget(def, dungeon)`: วน `i = 0..dungeon.PlayerCount-1`: `entry = dungeon.GetPlayer(i)`; `entry.Status == InDungeon && entry.Floor == _floor.Value`; หา `PlayerObject` จาก `dungeon.NetworkManager` (null-safe); `pos = playerObject.transform.position`; `dist = HorizontalDistance(transform.position, pos)`; `if (dist > def.AggroRange) continue;` `if (HorizontalDistance(transform.position, _spawnPosition) > def.LeashRange + 0.01f) continue;` เก็บผู้เล่นที่ dist น้อยสุด; ไม่มี → `NoCarrier`
    - `MoveTowards(Vector3 dest, float speed, float dt, float leash)`: `Vector3 pos = transform.position; Vector3 delta = dest - pos; delta.y = 0f; float len = delta.magnitude; if (len < 0.0001f || speed <= 0f) return; float step = Mathf.Min(speed * dt, len); Vector3 next = pos + delta / len * step; Vector3 fromSpawn = next - _spawnPosition; fromSpawn.y = 0f; if (fromSpawn.magnitude > leash) { next = _spawnPosition + fromSpawn.normalized * leash; } next.y = pos.y; transform.position = next; FaceTowards(dest);`
    - `FaceTowards(Vector3 target)`: `Vector3 dir = target - transform.position; dir.y = 0f; if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);`
    - `ResolveAttack(def, dungeon, skill)`:
      ```
      ulong target = _targetClientId;
      if (target == DungeonPlayerEntry.NoCarrier) return;
      if (!dungeon.TryGetPlayer(target, out DungeonPlayerEntry entry) || entry.Status != DungeonPlayerStatus.InDungeon || entry.Floor != _floor.Value) return;
      if (!TryGetPlayerObject(target, dungeon, out GameObject playerObject)) return;
      PlayerCombat combat = playerObject.GetComponent<PlayerCombat>();
      if (combat == null || !combat.IsSpawned) return;
      if (!MonsterRules.SkillHits(skill, transform.position, transform.forward, playerObject.transform.position, def)) return;
      float damage = MonsterRules.SkillDamage(def, _level.Value, skill);
      AttackHit?.Invoke(this, skill, target, damage);
      if (skill == MonsterSkillKind.ManaBite)
      {
          PlayerInventory inventory = playerObject.GetComponent<PlayerInventory>();
          if (inventory != null && inventory.IsSpawned) inventory.ServerDrainMana(CombatRules.ManaSlimeManaDrain);
      }
      combat.ServerApplyDamage(damage);
      ```
    - `ServerApplyDamage(amount, attackerClientId)`:
      ```
      if (!IsSpawned || !IsServer || _dead || amount <= 0f) return false;
      float before = _hp.Value;
      _hp.Value = Mathf.Max(0f, before - amount);
      Damaged?.Invoke(this, attackerClientId, before - _hp.Value, _hp.Value);
      if (_hp.Value <= 0f) { ServerDie(attackerClientId); return true; }
      return false;
      ```
    - `ServerDie(killer)`: `_dead = true; _windupActive = false; _state.Value = MonsterAiState.Dead; _hp.Value = 0f; int floor = _floor.Value; Vector3 deathPos = transform.position; MonsterDirector director = _director; Died?.Invoke(this, killer); if (director != null) director.HandleMonsterDied(this, killer, floor, deathPos); if (IsSpawned && NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn(true);`
  - **`MonsterDirector.TrySpawnForActiveRun()`:**
    - เงื่อนไขเริ่ม: `if (!IsSpawned || !IsServer || _dungeon == null || !_dungeon.IsActive) return false;`
    - หา `DungeonRunView view` = first `FindObjectsByType<DungeonRunView>(FindObjectsSortMode.None)` ที่ `view.IsBuilt && view.BuiltDay == _dungeon.RunDay && view.BuiltSeed == _dungeon.RunSeed`; ถ้าไม่พบ → `return false;` (รอ presenter สร้างห้องในเฟรมถัดไป — ไม่ log)
    - Preflight: ทุก kind ใน `{ManaSlime, StormBird, WaterCrab, RoyalWarden}`: `prefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));` ถ้า prefab null หรือ `!IsPrefabRegistered(prefab)` (วน `NetworkManager.NetworkConfig.Prefabs.Prefabs` เทียบ `entry.Prefab == prefab`) → `if (!_warnedMissingPrefabs) { Debug.LogWarning("[MonsterDirector] Monster prefabs missing or not registered on NetworkManager; skipping spawn."); _warnedMissingPrefabs = true; }` `_spawnedForRun = true; _spawnRunDay = _dungeon.RunDay; _spawnRunSeed = _dungeon.RunSeed; return false;`
    - `DespawnAll(); _warnedMissingPrefabs = false; int seed = _dungeon.RunSeed; DungeonRunLayout run = DungeonGenerator.GenerateRun(seed); int nextId = 0; int spawned = 0;`
    - วน `floor = 1..5`: `layout = run.GetFloor(floor); List<Vector3> points = view.GetMonsterSpawnPoints(floor); if (points.Count != layout.CellCount * DungeonRules.MonsterSpawnMarkerCount) { Debug.LogWarning("[MonsterDirector] Unexpected spawn point count on floor " + floor); continue; }` `int level = DungeonRules.MonsterLevelForFloor(floor);` วน `cellIndex = 0..layout.CellCount-1`: `cell = layout.GetCell(cellIndex); int count = MonsterRules.MonsterCountForRoom(cell.Kind); if (count <= 0) continue; Vector3 roomCenter = DungeonRules.CellCenter(floor, cell.X, cell.Y);` วน `slot = 0..count-1`: `MonsterKind kind = cell.Kind == DungeonRoomKind.Finale ? MonsterKind.RoyalWarden : MonsterRules.MonsterKindForSpawn(floor, slot); Vector3 spawnPos = points[cellIndex * DungeonRules.MonsterSpawnMarkerCount + slot]; Vector3 patrol = MonsterRules.PatrolTarget(kind, spawnPos, roomCenter); MonsterAgent agent = SpawnMonster(kind, nextId, level, floor, spawnPos, patrol); if (agent != null) { nextId++; spawned++; }`
    - `_spawnedForRun = true; _spawnRunDay = _dungeon.RunDay; _spawnRunSeed = _dungeon.RunSeed; return spawned > 0;`
    - `SpawnMonster`: `prefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind)); GameObject go = Instantiate(prefab, spawnPos, Quaternion.identity); go.name = "Monster_" + monsterId + "_" + kind; NetworkObject no = go.GetComponent<NetworkObject>(); if (no == null) { Destroy(go); return null; } no.Spawn(true); MonsterAgent agent = go.GetComponent<MonsterAgent>(); if (agent == null) { no.Despawn(true); return null; } agent.ConfigureServer(monsterId, level, floor, spawnPos, patrolPoint, this); _monsters.Add(agent); return agent;`
    - `DespawnAll()`: copy `_monsters` ลง array; foreach `if (agent != null) { NetworkObject no = agent.NetworkObject; if (no != null && no.IsSpawned) no.Despawn(true); else Destroy(agent.gameObject); }`; `_monsters.Clear(); _lastAttackTime.Clear();`
    - `HandleMonsterDied(agent, killerClientId, floor, deathPosition)`:
      ```
      _monsters.Remove(agent);
      if (_dungeon == null) _dungeon = GetComponent<DungeonManager>();
      if (_dungeon == null) return;
      MonsterDefinition def = MonsterDatabase.ForKind(agent.Kind);
      int count = MonsterRules.RollDropCount(def, _dungeon.RunSeed, agent.MonsterId);
      if (count > 0 && def != null && def.DropPart != MonsterPartKind.None)
          _dungeon.ServerAddPartDrop(def.DropPart, count, floor, deathPosition + Vector3.up * MonsterRules.DropHeightOffset);
      bool wasBoss = agent.Kind == MonsterKind.RoyalWarden;
      ushort id = (ushort)agent.MonsterId;
      MonsterKind kind = agent.Kind;
      if (wasBoss) _dungeon.ServerMarkBossDefeated();
      MonsterDied?.Invoke(id, kind, floor, killerClientId, deathPosition);
      ```
      (อ่าน `agent.Kind/MonsterId` ก่อน `MonsterDied` และก่อน `MonsterAgent.ServerDie` despawn — ปลอดภัยเพราะ HandleMonsterDied ถูกเรียกก่อน Despawn)
    - `ServerMeleeAttack(attackerClientId, aimDirection)`:
      ```
      if (!IsSpawned || !IsServer) return AttackResult.NotServer;
      if (_dungeon == null) _dungeon = GetComponent<DungeonManager>();
      if (_dungeon == null || !_dungeon.IsActive) return AttackResult.NotActive;
      if (!_dungeon.TryGetPlayer(attackerClientId, out DungeonPlayerEntry entry) || entry.Status != DungeonPlayerStatus.InDungeon) return AttackResult.NotAllowed;
      if (_dungeon.IsCarryingBody(attackerClientId)) return AttackResult.CarryingBody;
      if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(attackerClientId, out NetworkClient client) || client.PlayerObject == null) return AttackResult.NotAllowed;
      float now = Time.time;
      if (_lastAttackTime.TryGetValue(attackerClientId, out float last) && now - last < CombatRules.AttackCooldownSeconds - 0.0001f) return AttackResult.OnCooldown;
      _lastAttackTime[attackerClientId] = now;
      Transform attacker = client.PlayerObject.transform;
      Vector3 origin = attacker.position;
      Vector3 aim = new Vector3(aimDirection.x, 0f, aimDirection.z);
      if (aim.sqrMagnitude < 0.0001f) aim = new Vector3(attacker.forward.x, 0f, attacker.forward.z);
      if (aim.sqrMagnitude < 0.0001f) aim = Vector3.forward;
      aim.Normalize();
      float cosHalf = Mathf.Cos(CombatRules.MeleeConeDegrees * 0.5f * Mathf.Deg2Rad);
      MonsterAgent best = null; float bestDist = float.MaxValue;
      for (int i = 0; i < _monsters.Count; i++)
      {
          MonsterAgent m = _monsters[i];
          if (m == null || !m.IsAlive || m.Floor != entry.Floor) continue;
          Vector3 to = m.transform.position - origin; to.y = 0f;
          float dist = to.magnitude;
          if (dist > CombatRules.MeleeRange + MonsterRules.HitRadius(m.Kind)) continue;
          if (dist > 0.001f && Vector3.Dot(aim, to / dist) < cosHalf) continue;
          if (dist < bestDist) { bestDist = dist; best = m; }
      }
      if (best == null) { AttackPerformed?.Invoke(attackerClientId, false); return AttackResult.Miss; }
      best.ServerApplyDamage(CombatRules.MeleeDamage, attackerClientId);
      AttackPerformed?.Invoke(attackerClientId, true);
      return AttackResult.Ok;
      ```
      (หลัง `best.ServerApplyDamage` ห้ามแตะ `best` อีก เพราะ อาจถูก despawn)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `MonsterDirectorTests.cs`** (พอร์ต **47945**)

harness: เหมือน `DungeonManagerHostTests.StartHost` + `AddNetworkPrefab` ของ prefab มอนทั้ง 4 (`Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind))`) + สร้าง `new GameObject("DungeonRunView").AddComponent<DungeonRunView>()` เก็บ `_runView` + เรียก `_runView.Bind(_dungeon)` (หรือให้ `DungeonBootstrap`? harness ไม่มี bootstrap → bind เอง) + `EnterNight()`; helper `WaitForMonsters(int expected = 25)` = `WaitUntil(() => _runView.IsBuilt && _director != null && _director.MonsterCount == expected, 5f)`; helper `PlacePlayer(Vector3 pos)` ตั้ง transform ของ `_player` + `Physics.SyncTransforms()` (เหมือน DungeonInteractorTests); helper `FirstMonsterOnFloor(int floor, MonsterKind kind)`; cleanup: destroy `_runViewGo`, `_director` ถูกทำลายกับ dungeon prefab, shutdown manager; `using System.Collections.Generic;`

Methods (6):
```csharp
[Test]
public void Prefabs_MonsterPrefabs_AndPartPickup_ExistWithContract()
{
    foreach (MonsterKind kind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
    {
        string path = MonsterRules.MonsterPrefabResourcePath(kind);
        GameObject prefab = Resources.Load<GameObject>(path);
        Assert.IsNotNull(prefab, "Missing Resources/" + path);
        Assert.IsTrue(prefab.name == MonsterRules.MonsterPrefabNameFor(kind), "Prefab name " + prefab.name);
        NetworkObject no = prefab.GetComponent<NetworkObject>();
        Assert.IsNotNull(no, path + " needs NetworkObject");
        Assert.AreNotEqual(0u, no.PrefabIdHash, path + " needs a valid NetworkObject hash");
        NetworkTransform nt = prefab.GetComponent<NetworkTransform>();
        Assert.IsNotNull(nt, path + " needs NetworkTransform");
        Assert.AreEqual(NetworkTransform.AuthorityModes.Server, nt.AuthorityMode);
        Assert.IsTrue(nt.Interpolate);
        MonsterAgent agent = prefab.GetComponent<MonsterAgent>();
        Assert.IsNotNull(agent, path + " needs MonsterAgent");
        Assert.AreEqual(kind, agent.Kind);
        Assert.IsNotNull(prefab.transform.Find("Body"), path + " needs a Body visual child");
        Assert.IsNull(prefab.GetComponentInChildren<Collider>(true), "Monsters do not need physics colliders in the greybox.");
    }
    GameObject pickup = Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath);
    Assert.IsNotNull(pickup, "Missing Resources/" + MonsterRules.PartPickupPrefabPath);
    Assert.IsNotNull(pickup.GetComponent<DungeonPartView>());
    BoxCollider box = pickup.GetComponent<BoxCollider>();
    Assert.IsNotNull(box);
    Assert.IsFalse(box.isTrigger);

    GameObject managerPrefab = Resources.Load<GameObject>("Network/DungeonManager");
    Assert.IsNotNull(managerPrefab.GetComponent<MonsterDirector>(), "DungeonManager prefab needs MonsterDirector (rebuild it).");
    Assert.AreEqual(4, MonsterDatabase.Count);
}

[UnityTest]
public IEnumerator Host_RunStart_SpawnsMonsters_ByRoomKindAndLevel()
{
    yield return StartHost();
    yield return EnterNight();
    yield return WaitForMonsters(25);
    Assert.IsNotNull(_director);
    Assert.AreEqual(25, _director.AliveCount);
    int seed = _dungeon.RunSeed;
    int nextId = 0;
    int expectedByFloor = 0;
    for (int floor = 1; floor <= 5; floor++)
    {
        DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
        List<Vector3> points = _runView.GetMonsterSpawnPoints(floor);
        int level = DungeonRules.MonsterLevelForFloor(floor);
        int floorCount = 0;
        for (int cellIndex = 0; cellIndex < layout.CellCount; cellIndex++)
        {
            DungeonCell cell = layout.GetCell(cellIndex);
            int count = MonsterRules.MonsterCountForRoom(cell.Kind);
            for (int slot = 0; slot < count; slot++)
            {
                MonsterAgent agent = _director.FindMonster(nextId);
                Assert.IsNotNull(agent, "Missing monster id " + nextId);
                MonsterKind expectedKind = cell.Kind == DungeonRoomKind.Finale ? MonsterKind.RoyalWarden : MonsterRules.MonsterKindForSpawn(floor, slot);
                Assert.AreEqual(expectedKind, agent.Kind, "monster " + nextId);
                Assert.AreEqual(level, agent.Level, "monster " + nextId);
                Assert.AreEqual(floor, agent.Floor, "monster " + nextId);
                MonsterDefinition def = MonsterDatabase.ForKind(expectedKind);
                Assert.AreEqual(MonsterRules.MaxHp(def, level), agent.MaxHp, 0.001f);
                Assert.AreEqual(agent.MaxHp, agent.Hp, 0.001f);
                Assert.AreEqual(MonsterAiState.Patrol, agent.State);
                Vector3 expectedPos = points[cellIndex * DungeonRules.MonsterSpawnMarkerCount + slot];
                Assert.AreEqual(expectedPos.x, agent.transform.position.x, 0.05f, "spawn x id " + nextId);
                Assert.AreEqual(expectedPos.z, agent.transform.position.z, 0.05f, "spawn z id " + nextId);
                nextId++;
                floorCount++;
                expectedByFloor++;
            }
        }
        if (floor == 1) Assert.AreEqual(4, floorCount, "Floor 1: 2 combat rooms x 2.");
        if (floor == 2) Assert.AreEqual(6, floorCount);
        if (floor == 3) Assert.AreEqual(6, floorCount);
        if (floor == 4) Assert.AreEqual(8, floorCount);
        if (floor == 5) Assert.AreEqual(1, floorCount, "Floor 5 has exactly one boss.");
    }
    Assert.AreEqual(25, expectedByFloor);
    Vector3 floor1Spawn = DungeonRules.StartSpawnPosition(DungeonGenerator.GenerateFloor(seed, 1));
    for (int i = 0; i < _director.MonsterCount; i++)
    {
        MonsterAgent m = _director.GetMonster(i);
        if (m.Floor == 1)
        {
            Assert.Greater(MonsterRules.HorizontalDistance(m.transform.position, floor1Spawn), 7.5f, "Entry room must stay monster-free so spawn campers are safe.");
        }
    }
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(_manager.LocalClientId));
    yield return null;
    yield return null;
    Assert.AreEqual(0, _director.MonsterCount, "Run end despawns every monster.");
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_Slime_Chases_Attacks_DrainsMana_AndLeashesBack()
{
    yield return StartHost();
    yield return EnterNight();
    yield return WaitForMonsters(25);
    MonsterAgent slime = FirstMonsterOnFloor(1, MonsterKind.ManaSlime);
    Assert.IsNotNull(slime);
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    PlayerInventory inventory = _player.GetComponent<PlayerInventory>();
    float manaBefore = inventory.Mana;

    // Stand 1.2 m from the slime (inside attack range 1.8): it winds up (0.25 s) and bites for 7.
    Vector3 attackSpot = slime.transform.position + new Vector3(0f, 0.05f, 1.2f);
    PlacePlayer(attackSpot);
    yield return WaitUntil(() => slime.State == MonsterAiState.Chase || slime.State == MonsterAiState.Attack, 2f);
    yield return WaitUntil(() => combat.Hp < 100f, 4f);
    Assert.AreEqual(100f - 7f, combat.Hp, 0.01f, "Level 2 slime bite deals 7.");
    Assert.That(inventory.Mana, Is.LessThan(manaBefore - 5f), "Mana Bite drains 10 mana.");

    // Walk far away: the slime disengages, returns to spawn and then patrols.
    PlacePlayer(new Vector3(0f, 0.05f, 0f));
    yield return WaitUntil(() => slime.State == MonsterAiState.Return || slime.State == MonsterAiState.Patrol, 3f);
    yield return WaitUntil(() => slime.State == MonsterAiState.Patrol, 6f);
    Assert.LessOrEqual(MonsterRules.HorizontalDistance(slime.transform.position, slime.SpawnPosition), 0.3f, "Returned to spawn before patrolling.");
    Vector3 patrolStart = slime.transform.position;
    yield return WaitUntil(() => MonsterRules.HorizontalDistance(slime.transform.position, patrolStart) > 0.2f, 5f);
    Assert.AreEqual(MonsterAiState.Patrol, slime.State);
    Assert.GreaterOrEqual(combat.Hp, 100f - 7f - 0.01f, "Stayed out of aggro after leaving.");
}

[UnityTest]
public IEnumerator Host_DeeperMonsters_UseTheirSkills_OnPlayer()
{
    yield return StartHost();
    yield return EnterNight();
    yield return WaitForMonsters(25);
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    for (int i = 0; i < 3; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host)); // floor 4
    Assert.AreEqual(4, _dungeon.LocalFloor);

    MonsterAgent bird = FirstMonsterOnFloor(4, MonsterKind.StormBird);
    Assert.IsNotNull(bird);
    Assert.AreEqual(8, bird.Level);
    PlacePlayer(bird.transform.position + new Vector3(0f, 0.05f, 4.5f)); // inside 7 m ranged range, outside melee
    yield return WaitUntil(() => combat.Hp < 100f, 4f);
    Assert.AreEqual(100f - 12f, combat.Hp, 0.01f, "Level 8 Gust Bolt deals 12.");

    combat.ServerResetHp();
    PlacePlayer(new Vector3(0f, 0.05f, 0f)); // disengage
    yield return new WaitForSeconds(0.2f);
    MonsterAgent crab = FirstMonsterOnFloor(4, MonsterKind.WaterCrab);
    Assert.IsNotNull(crab);
    Assert.AreEqual(8, crab.Level);
    // Stand directly in front of the crab at 3.5 m (jaws facing +Z when it turns to us).
    PlacePlayer(crab.transform.position + new Vector3(0f, 0.05f, 3.5f));
    yield return WaitUntil(() => combat.Hp < 100f, 5f);
    Assert.AreEqual(100f - 14f, combat.Hp, 0.01f, "Level 8 Water Jet deals 14.");
    combat.ServerResetHp();
    PlacePlayer(new Vector3(0f, 0.05f, 0f));
}

[UnityTest]
public IEnumerator Host_Boss_UsesSlamAndNova_AndDyingUnlocksAltar()
{
    yield return StartHost();
    yield return EnterNight();
    yield return WaitForMonsters(25);
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host)); // floor 5
    Assert.AreEqual(5, _dungeon.LocalFloor);
    MonsterAgent boss = FirstMonsterOnFloor(5, MonsterKind.RoyalWarden);
    Assert.IsNotNull(boss);
    Assert.AreEqual(10, boss.Level);
    Assert.AreEqual(120f, boss.MaxHp, 0.001f);

    // Spawn point is 5.39 m from the boss: inside BloodNova range (5.5), outside slam (2.8).
    yield return WaitUntil(() => combat.Hp < 100f, 4f);
    Assert.AreEqual(100f - 28.5f, combat.Hp, 0.01f, "Blood Nova at level 10 deals 28.5.");
    combat.ServerResetHp();

    // Step next to the boss: Royal Slam (19) with its 0.5 s windup.
    PlacePlayer(boss.transform.position + new Vector3(0f, 0.05f, 2.2f));
    yield return WaitUntil(() => combat.Hp <= 100f - 19f - 0.01f || Mathf.Abs(combat.Hp - 81f) < 0.01f, 5f);
    Assert.AreEqual(81f, combat.Hp, 0.01f, "Royal Slam at level 10 deals 19.");
    combat.ServerResetHp();
    PlacePlayer(new Vector3(0f, 0.05f, 0f));
    yield return null;

    int bossDied = 0; ushort bossDiedId = 0; ulong bossKiller = ulong.MaxValue;
    boss.Died += (m, killer) => { bossDied++; bossDiedId = (ushort)m.MonsterId; bossKiller = killer; };
    int bossEvent = 0; _dungeon.BossDefeatedEvent += () => bossEvent++;
    int before = _dungeon.PartCount;
    ushort expectedBossId = (ushort)boss.MonsterId;
    Assert.IsTrue(boss.ServerApplyDamage(500f, host));
    Assert.IsFalse(boss.IsAlive);
    Assert.IsTrue(_dungeon.BossDefeated);
    Assert.AreEqual(1, bossEvent);
    Assert.AreEqual(1, bossDied);
    Assert.AreEqual(expectedBossId, bossDiedId);
    Assert.AreEqual(host, bossKiller);
    Assert.AreEqual(before + 1, _dungeon.PartCount, "Boss always drops a Warden Crown Shard stack.");
    DungeonPartEntry drop = _dungeon.GetPart(before);
    Assert.AreEqual(MonsterPartKind.WardenCrownShard, drop.PartKind);
    Assert.That(drop.Count, Is.InRange(1, 2));
    Assert.AreEqual((byte)5, drop.Floor);
    Assert.AreEqual(24, _director.MonsterCount);
    Assert.IsNull(_director.FindMonster(24));
    Assert.AreEqual("The royal altar hums, waiting for the royal blade.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, _dungeon.BossDefeated).Text);
    _cycle.ServerConfigureDayDuration(10f);
}

[UnityTest]
public IEnumerator Host_PlayerMelee_KillsLowLevelMonster_DropsPart_AndPickupWorks()
{
    yield return StartHost();
    yield return EnterNight();
    yield return WaitForMonsters(25);
    ulong host = _manager.LocalClientId;
    PlayerCombat combat = _player.GetComponent<PlayerCombat>();
    MonsterAgent slime = FirstMonsterOnFloor(1, MonsterKind.ManaSlime);
    Assert.IsNotNull(slime);
    Vector3 aim = (slime.transform.position - _player.transform.position); aim.y = 0f; aim.Normalize();
    PlacePlayer(slime.transform.position - aim * 1.6f);
    Assert.AreEqual(AttackResult.Ok, _director.ServerMeleeAttack(host, aim));
    Assert.AreEqual(6f, slime.Hp, 0.01f, "Light hit deals 6; Lv2 slime has 12.");
    Assert.AreEqual(AttackResult.OnCooldown, _director.ServerMeleeAttack(host, aim));
    yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
    Assert.AreEqual(AttackResult.Miss, _director.ServerMeleeAttack(host, -aim), "Swinging away misses.");
    yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
    int monsterDied = 0; ushort diedId = 0; ulong killer = ulong.MaxValue; Vector3 diedPos = Vector3.zero;
    _director.MonsterDied += (id, kind, floor, kil, pos) => { monsterDied++; diedId = id; killer = kil; diedPos = pos; };
    Assert.AreEqual(AttackResult.Ok, _director.ServerMeleeAttack(host, aim));
    Assert.AreEqual(1, monsterDied);
    Assert.AreEqual(slimeId, diedId);
    Assert.AreEqual(host, killer);
    Assert.AreEqual(24, _director.MonsterCount);
    Assert.AreEqual(1, _dungeon.PartCount);
    DungeonPartEntry drop = _dungeon.GetPart(0);
    Assert.AreEqual(MonsterPartKind.ManaSlimeGel, drop.PartKind);
    Assert.That(drop.Count, Is.InRange(1, 2));
    Assert.AreEqual((byte)1, drop.Floor);
    Assert.AreEqual(0.3f, drop.Position.y, 0.01f);
    Assert.AreEqual(AttackResult.NotAllowed, _director.ServerMeleeAttack(999UL, aim));

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerAddTestParticipant(7UL));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, host));
    yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
    Assert.AreEqual(AttackResult.CarryingBody, _director.ServerMeleeAttack(host, aim));

    Assert.AreEqual(DungeonActionResult.CarryingBody, _dungeon.ServerExtract(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
    _cycle.ServerConfigureDayDuration(10f);
}
```
> เกณฑ์: เทสต์ต้องคอมไพล์และผ่านตามพฤติกรรมที่ pin; ค่าที่ assert มาจาก `MonsterRules`/`CombatRules` (Lv2 slime dmg 7, mana drain 10, Lv8 bird 12, Lv8 crab 14, Lv10 boss slam 19 / nova 28.5, melee 6, cooldown 0.45); helper `FirstMonsterOnFloor(int floor, MonsterKind kind)` วน `_director.GetMonster(i)` หา `m.Floor == floor && m.Kind == kind && m.IsAlive` ตัวแรก (Assert.Fail ถ้าไม่พบ); `PlacePlayer(Vector3 pos)` ตั้ง `_player.transform.position = pos; Physics.SyncTransforms();`

- [ ] **Step 2: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.MonsterDirectorTests -o TestResults/p7-monsters-fail.xml`
Expected: FAIL — compile error (`MonsterAgent`, `MonsterDirector`, `MonsterPrefabBuilder` ไม่มี)

- [ ] **Step 3: สร้าง `DungeonPartView.cs`, `MonsterAgent.cs`, `MonsterDirector.cs`, `MonsterPrefabBuilder.cs` + แก้ `PlayerCombat.cs`, `DungeonManagerPrefabBuilder.cs`**

- `MonsterPrefabBuilder`:
  - วัสดุ (URP/Lit แบบ `DungeonRoomBuilder.CreateOrUpdateMaterial`): `M_MonsterSlime` color (0.25,0.55,0.85), `M_MonsterBird` (0.75,0.70,0.25), `M_MonsterCrab` (0.20,0.45,0.50), `M_MonsterBoss` (0.55,0.10,0.12), `M_MonsterPart` (0.85,0.68,0.20)
  - `BuildMonster(kind)`: root `Monster_{Kind}` → `NetworkObject`, `NetworkTransform` (`AuthorityMode = AuthorityModes.Server`, `Interpolate = true`), `MonsterAgent` (`SerializedObject(agent).FindProperty("kind").enumValueIndex = (int)kind` — หรือ `intValue`), ลูก `"Body"`: primitive (destroy collider) ตามชนิด: ManaSlime Sphere at (0,0.45,0) scale (1.1,0.9,1.1) material slime; StormBird Capsule at (0,0.8,0) scale (0.6,0.8,0.6) material bird; WaterCrab Cube at (0,0.5,0) scale (1.4,0.8,1.0) material crab; RoyalWarden Capsule at (0,1.3,0) scale (1.6,2.2,1.6) material boss + ลูก `"Crown"` Cube at (0,2.55,0) scale (1.0,0.25,1.0) material boss → `PrefabUtility.SaveAsPrefabAsset(root, PrefabPathFor(kind))`, `DestroyImmediate(root)`, `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab)`
  - `BuildPartPickup()`: Cube primitive `MonsterPartPickup` scale (0.4,0.4,0.4) — เก็บ BoxCollider ไว้ (non-trigger), material part, `AddComponent<DungeonPartView>()`, save `PartPickupPath`
  - `BuildAll()`: `Directory.CreateDirectory` 2 โฟลเดอร์ + `Assets/Resources/Dungeon/Rooms` (มีอยู่แล้ว), refresh, loop 4 kinds `BuildMonster`, `BuildPartPickup`, `AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); Debug.Log("[MonsterPrefabBuilder] Built " + MonstersDir);` (คืน prefab ผ่าน `AssetDatabase.LoadAssetAtPath` ถ้าต้องใช้)
- `DungeonManagerPrefabBuilder.Build()`: เพิ่ม `root.AddComponent<MonsterDirector>();` (หลัง `dungeonSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน save) — `NetworkObject` อยู่บน root แล้ว
- `PlayerCombat.cs`: เพิ่ม `_attackAction` + `TryAttack` + RPC ตาม Interfaces; `TryAttack`: `if (!IsSpawned || !IsOwner) return false; if (Time.time - _lastAttackTime < CombatRules.AttackCooldownSeconds) return false; EnsureDungeon(); if (_dungeon == null || !_dungeon.IsSpawned || _dungeon.LocalPlayerStatus != DungeonPlayerStatus.InDungeon) return false; if (_dungeon.IsCarryingBody(NetworkManager.LocalClientId)) return false; Vector3 aim = _playerCamera != null ? _playerCamera.transform.forward : transform.forward; _lastAttackTime = Time.time; RequestAttackServerRpc(aim); return true;`

ตรวจ `unity status` → เรียกเมนู **ChromaDemo > Combat > Rebuild Monster Prefabs** และ **ChromaDemo > Dungeon > Rebuild DungeonManager Prefab** (สำคัญ: prefab `DungeonManager` ต้องมี `MonsterDirector`) → ตรวจไฟล์ `Assets/Resources/Network/Monsters/Monster_*.prefab` (4), `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab`, `Assets/Resources/Network/DungeonManager.prefab`

- [ ] **Step 4: รันเทสต์เพื่อยืนยันผ่าน + เทสต์เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.MonsterDirectorTests -o TestResults/p7-monsters-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonManagerHostTests -o TestResults/p7-dungeon-manager-pass3.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonRunViewTests -o TestResults/p7-runview-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonInteractorTests -o TestResults/p7-interactor-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerCombatTests -o TestResults/p7-player-combat-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonBodyReviveTests -o TestResults/p7-body-pass3.xml`
Expected: PASS ทุกชุด (ใหม่ 6; `DungeonRunViewTests` ต้องไม่มี LogError จาก MonsterDirector)

- [ ] **Step 5: Commit** — ข้าม (ไม่มี git)

---

### Task 6: การแสดงผล/สั่งการ — `DungeonRunView` part views + `DungeonInteractor` (Part/Body/Revive/Altar) + `CombatHud` + ผูก HUD ใน `PlayerCombat`

**Files:**
- Modify: `Assets/Scripts/Dungeon/DungeonRunView.cs`, `Assets/Scripts/Dungeon/DungeonInteractor.cs`, `Assets/Scripts/Combat/PlayerCombat.cs` (เพิ่ม `_hud`, `EnsureHud`/Unbind)
- Create: `Assets/Scripts/Combat/CombatHud.cs`
- Test: `Assets/Tests/PlayMode/CombatHudTests.cs` (พอร์ต 47946), `Assets/Tests/PlayMode/CombatInteractorTests.cs` (พอร์ต 47947), `Assets/Tests/PlayMode/CombatRunViewTests.cs` (พอร์ต 47948)

**Interfaces:**
- Consumes: Task 1–5 ทั้งหมด (`DungeonPartEntry`, `DungeonPartView`, `CombatRules.ResolveBodyPrompt/FormatHpLine/CarryHintText/DownedText/TargetLookRange/TargetLookConeDegrees`, `MonsterRules.ResolvePartPrompt/FormatMonsterHpLine/PartPickupPrefabPath`, `DungeonRules.ResolveExitPrompt` 4-arg, `ResolveFinaleAltarPrompt` 3-arg, `DungeonBodyView.ClientId/IsPickupActive/ConfigureOwner`, `PlayerCombat.Hp/MaxHp/IsDownedLocal/IsCarryingBodyLocal/CarriedBodyClientIdLocal/BoundDungeon/CameraTransform`, `MonsterAgent.Kind/Level/Floor/Hp/MaxHp/IsAlive`, `MonsterDatabase.ForKind`, `DungeonManager.TryGetPart/IsPartTaken/GetPartEnd/PartCount/GetPlayerNumber/TryGetCarriedBody/BossDefeated/TryGetPlayer/LocalFloor/LocalPlayerStatus`, `DungeonHud` เดิม)
- Produces:
  - `DungeonRunView`: `private Dictionary<ushort, DungeonPartView> _partViews`, `private GameObject _partPrefab`; `public int PartViewCount => _partViews.Count;` `public bool TryGetPartView(ushort dropId, out DungeonPartView view)`; `Clear()` เพิ่ม `_partViews.Clear(); _partPrefab = null;`? ( garder `_partPrefab` cache ได้; ล้าง `_partViews`); `Update()` หลัง `SyncRelicVisibility` → `SyncPartViews(_manager); SyncPartVisibility(_manager);`; `SyncPartViews`: วน `i=0..manager.PartCount-1`: `entry = manager.GetPart(i)`; ถ้ามีใน `_partViews` แล้วข้าม; โหลด prefab `Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath)` (null → `Debug.LogError("[DungeonRunView] Missing part pickup prefab Resources/" + MonsterRules.PartPickupPrefabPath); return;`); `Instantiate(_partPrefab, entry.Position, Quaternion.identity, _root.transform)` name `"PartDrop_" + entry.DropId`; `DungeonPartView view = go.GetComponent<DungeonPartView>(); if (view == null) { Destroy(go); continue; } view.Configure(entry.DropId, entry.PartKind, entry.Count); _partViews[entry.DropId] = view;`; `SyncPartVisibility`: `bool taken = manager.IsPartTaken(pair.Key); if (view.gameObject.activeSelf == taken) view.gameObject.SetActive(!taken);`
  - `DungeonInteractor`:
    - fields: `private DungeonBodyView _hitBody; private DungeonPartView _hitPart;` (reset null ใน `EvaluatePrompt`); `HitBufferSize` เพิ่มเป็น 32
    - `EvaluatePrompt` `if (nearest != null)` block: คำนวณ `ulong localClientId = _manager.NetworkManager != null ? _manager.NetworkManager.LocalClientId : 0UL;` `bool carrying = _manager.TryGetCarriedBody(localClientId, out ulong carriedBodyId); int carriedNumber = carrying ? _manager.GetPlayerNumber(carriedBodyId) : 0;`
      - Exit branch: `prompt = DungeonRules.ResolveExitPrompt(inDungeon, floor, carrying, carriedNumber);`
      - ใน chain ต่อจาก Relic: `DungeonPartView part = nearest.GetComponentInParent<DungeonPartView>();` → ถ้า != null: `_hitPart = part; bool taken = !part.gameObject.activeInHierarchy || (_manager.TryGetPart(part.DropId, out DungeonPartEntry pe) && pe.Taken); int partFloor = _manager.TryGetPart(part.DropId, out DungeonPartEntry pe2) ? pe2.Floor : 0; prompt = MonsterRules.ResolvePartPrompt(taken, inDungeon, partFloor, floor, part.PartKind, part.Count, weight, capacity);`
      - ไม่งั้น `DungeonBodyView body = nearest.GetComponentInParent<DungeonBodyView>();` → ถ้า != null: `_hitBody = body; ulong bodyClientId = body.ClientId; bool exists = _manager.TryGetPlayer(bodyClientId, out DungeonPlayerEntry be); int number = _manager.GetPlayerNumber(bodyClientId); prompt = CombatRules.ResolveBodyPrompt(inDungeon, floor, exists ? be.Floor : 0, exists, exists && be.Status == DungeonPlayerStatus.Body, number, carrying);`
      - ไม่งั้น Vendor (เดิม) → Altar: `prompt = DungeonRules.ResolveFinaleAltarPrompt(inDungeon, floor, _manager.BossDefeated);`
    - `TryInteract` switch เพิ่ม: `case DungeonPromptKind.Revive: _manager.RequestReviveCarried(); return true;` `case DungeonPromptKind.Part: if (_hitPart == null) return false; _manager.RequestPickupPart(_hitPart.DropId); return true;` `case DungeonPromptKind.Body: if (_hitBody == null) return false; _manager.RequestPickupBody(_hitBody.ClientId); return true;`
  - `CombatHud` (`MonoBehaviour`): `CanvasName = "CombatCanvas"`, `PanelName = "CombatPanel"`, `HpTextName = "HpText"`, `StateTextName = "StateText"`; properties `BoundCombat`, `HpText`, `StateText`, `IsBound => _combat != null`; static `FormatHp(float hp, float maxHp) => CombatRules.FormatHpLine(hp, maxHp)`; static `FormatMonsterTarget(string displayName, int level, float hp, float maxHp) => MonsterRules.FormatMonsterHpLine(displayName, level, hp, maxHp)`; `Bind(PlayerCombat combat)` / `Unbind()`; `Awake` สร้าง UI (`Awake`: BuildUi → SetTexts("", "") → SetVisible(false)); **สร้างแบบเดียวกับ `DungeonHud.BuildUi`**: canvas `CombatCanvas` (ScreenSpaceOverlay + CanvasScaler + GraphicRaycaster), panel `CombatPanel` top-right `(16, 448, 320, 76)` image black alpha 0.55, `HpText` top-left `(12, 8, 296, 24)` fontSize 16, `StateText` top-left `(12, 36, 296, 24)` fontSize 14, `raycastTarget=false`, Overflow; `Update`: `if (_combat == null) return; if (!_combat.IsSpawned) { Unbind(); return; } Refresh();`; `Refresh`: `_hpText.text = FormatHp(_combat.Hp, _combat.MaxHp); _stateText.text = BuildState();`; `BuildState`: (1) `if (_combat.IsDownedLocal) return CombatRules.DownedText;` (2) `if (_combat.IsCarryingBodyLocal) { DungeonManager m = _combat.BoundDungeon; int number = m != null ? m.GetPlayerNumber(_combat.CarriedBodyClientIdLocal) : 0; return CombatRules.CarryHintText(number); }` (3) `MonsterAgent target = FindLookTarget(); if (target != null) { MonsterDefinition def = MonsterDatabase.ForKind(target.Kind); string name = def != null ? def.DisplayName : target.Kind.ToString(); return FormatMonsterTarget(name, target.Level, target.Hp, target.MaxHp); } return string.Empty;`; `FindLookTarget`: `Transform cam = _combat.CameraTransform; Vector3 camPos = cam.position; Vector3 camFwd = cam.forward; float cosHalf = Mathf.Cos(CombatRules.TargetLookConeDegrees * Mathf.Deg2Rad); DungeonManager m = _combat.BoundDungeon; int localFloor = m != null ? m.LocalFloor : 0; MonsterAgent best = null; float bestDist = CombatRules.TargetLookRange; foreach (MonsterAgent monster in FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None)) { if (monster == null || !monster.IsAlive) continue; if (localFloor != 0 && monster.Floor != localFloor) continue; Vector3 to = monster.transform.position + Vector3.up * 0.5f - camPos; float dist = to.magnitude; if (dist <= 0.0001f || dist > CombatRules.TargetLookRange) continue; if (Vector3.Dot(to / dist, camFwd) < cosHalf) continue; if (dist < bestDist) { bestDist = dist; best = monster; } } return best;`
  - `PlayerCombat` เพิ่ม (Task 6): `private CombatHud _hud;` `public CombatHud BoundHud => _hud;`; ใน owner `Update`: เรียก `EnsureHud();` ก่อนอ่าน state (หลัง EnsureDungeon); `EnsureHud()`: `if (_hud == null) _hud = FindFirstObjectByType<CombatHud>(); if (_hud != null && _hud.BoundCombat != this) _hud.Bind(this);`; `OnDisable`: ถ้า `_hud != null && _hud.BoundCombat == this` → `_hud.Unbind(); _hud = null;` (ทำก่อน DisableActions/แบบเดียวกับ DungeonInteractor)
  - `CombatHud` ต้องไม่ทำให้ PlayerCombat ของ remote copies ผูก HUD — `EnsureHud` อยู่ใน owner Update เท่านั้น (`if (!IsSpawned || !IsOwner) return;`) ✓; `CombatHud.Awake` ต้องไม่เรียก `FindFirstObjectByType<PlayerCombat>` (ผูกผ่าน PlayerCombat เท่านั้น + test เรียก `Bind` เอง)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CombatHudTests.cs`** (พอร์ต 47946)
  Methods (4):
  1. `Hud_BuildsUi_HiddenUntilBound` — `new GameObject("CombatHud").AddComponent<CombatHud>()`; yield; `transform.Find("CombatCanvas")` มี `Canvas` (ScreenSpaceOverlay, `enabled == false`), `CombatCanvas/CombatPanel/HpText` + `StateText` เป็น `Text`; `BoundCombat == null`, `IsBound == false`, `HpText == ""`, `StateText == ""`; `CombatHud.FormatHp(75f, 100f) == "HP: 75/100"`; `CombatHud.FormatMonsterTarget("Mana Slime", 2, 12f, 12f) == "Mana Slime Lv 2: HP 12/12"`.
  2. `Hud_Bound_ShowsHp_AndUpdates` — host harness (player prefab + cycle + economy + dungeon เหมือน `PlayerCombatTests`) + สร้าง `new GameObject("CombatHud").AddComponent<CombatHud>()` ก่อน `EnterNight()`; หลัง `EnterNight()` + `yield return null` → `Assert.AreSame(combat, _hud.BoundCombat)` (PlayerCombat.EnsureHud ผูกเอง), canvas enabled, `HpText == "HP: 100/100"`, `StateText == ""`; `combat.ServerApplyDamage(30f)` → yield → `HpText == "HP: 70/100"`; `_hud.Unbind()` → `BoundCombat == null`, canvas disabled, `HpText == ""`, `StateText == ""`; `_hud.Bind(combat)` → yield → `BoundCombat == combat`, canvas enabled, `HpText == "HP: 70/100"`.
  3. `Hud_ShowsDowned_AndCarryHint` — ต่อจาก host harness: `dungeon.ServerAddTestParticipant(7UL)`, `dungeon.ServerAddTestParticipant(8UL)`; `dungeon.ServerMarkDead(7UL)`; `dungeon.ServerPickupBody(7UL, host)` → yield → `hud.StateText == "Carrying Player 2's body - [E] Drop"`; `dungeon.ServerDropBody(host)` → yield → `StateText == ""`; `combat.ServerApplyDamage(500f)` (host ตาย; ยังมี 7,8 alive → run ไม่จบ) → yield ×2 → `StateText == CombatRules.DownedText`; `dungeon.ServerPickupBody(host, 7UL)` + `dungeon.ServerReviveCarriedBody(7UL)` → yield ×2 → `StateText == ""`; `HpText == "HP: 50/100"`.
  4. `Hud_ShowsMonsterTargetHp_WhenLookingAtMonster` — host harness + `DungeonRunView` bound + monster prefabs registered (เหมือน `MonsterDirectorTests` harness) + `CombatHud` สร้างใน scene ก่อน night; `EnterNight` + `WaitUntil(() => director.MonsterCount == 25)`; หา slime ชั้น 1; วางผู้เล่นห่าง slime 2.5 ม. ที่ `slime.transform.position + new Vector3(0f, 0.05f - slime.transform.position.y, -2.5f)` แล้วหันไปทาง slime: `Vector3 dir = slime.transform.position - _player.transform.position; dir.y = 0f; _player.transform.rotation = Quaternion.LookRotation(dir.normalized); Physics.SyncTransforms();` (กล้องลูก `Main Camera` localRotation identity → camera forward = player forward); `yield return null; yield return null;` → `hud.StateText == "Mana Slime Lv 2: HP 12/12"`; `director.ServerMeleeAttack(host, dir.normalized)` Ok → yield → `hud.StateText == "Mana Slime Lv 2: HP 6/12"`; หันหนี (`_player.transform.rotation = Quaternion.LookRotation(-dir.normalized); Physics.SyncTransforms();`) → yield → `hud.StateText == ""`.

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `CombatInteractorTests.cs`** (พอร์ต 47947; `InputTestFixture` แบบ `DungeonInteractorTests`: keyboard+mouse, host harness เดียวกับ `DungeonInteractorTests` + `DungeonHud` + helper `ReplaceStation<T>`, `PlacePlayer`, `FaceStation` = วางผู้เล่นที่ (0,0.05,3) หันไป -Z เงย 20° (เหมือน DungeonInteractorTests); station วางที่ origin โดย collider 1.4³ center (0,0.8,0))
  Methods (3):
  1. `Interact_PartPickup_PromptWeightAndPickup` — `StartRun()` (`_dungeon.ServerStartRun(1, 777)`); สร้าง `DungeonPartView` station: `DungeonPartView part = ReplaceStation<DungeonPartView>("TestPart"); part.Configure(0, MonsterPartKind.ManaSlimeGel, 2);` ต้องมี entry จริงใน manager: `int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 2, 1, Vector3.zero); Assert.AreEqual(0, dropId); part.Configure(dropId, MonsterPartKind.ManaSlimeGel, 2);` `FaceStation(); yield return null;` `DungeonPrompt prompt = _interactor.RefreshPrompt();` → `IsActionable`, Kind `Part`, Ok, `"Take Mana Slime Gel x2 (1.0 kg): [E]"`; `Assert.IsTrue(_interactor.TryInteract()); yield return WaitUntil(() => _inventory.MonsterPartCount == 2, 3f);` `Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);` `prompt2 = _interactor.RefreshPrompt(); Assert.IsFalse(prompt2.IsActionable);` (Taken → None) ; TooHeavy: `_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6);` (weight 1.0+9.0=10.0) `int heavyDrop = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 1, 1, Vector3.zero); part.Configure(heavyDrop, MonsterPartKind.ManaSlimeGel, 1); yield return null;` prompt → `TooHeavy`, `"Monster part: Too heavy (carry 10.5/10.0)"`, not actionable, `TryInteract()` false, `MonsterPartCount` ยัง 8.
  2. `Interact_BodyAndExit_ReviveFlow` —
     - `_dungeon.ServerAddTestParticipant(7UL);` `_dungeon.ServerAddTestParticipant(8UL);` `StartRun();` `Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));` สร้าง body station: `DungeonBodyView body = ReplaceStation<DungeonBodyView>("TestBody"); body.ConfigureOwner(7UL); FaceStation(); yield return null; yield return null;` `RefreshPrompt()` → Kind `Body`, Ok, `"Carry Player 2's body: [E]"`; `TryInteract()` → `WaitUntil(() => _dungeon.IsCarryingBody(_hostId), 3f)`; prompt ยังเป็น? (body ถูกแบกแล้ว → collider ปิดเองใน Update ของ DungeonBodyView → prompt None) `yield return null; Assert.AreEqual(DungeonPrompt.None.HasTarget, _interactor.RefreshPrompt().HasTarget);` สร้าง Exit station: `ReplaceStation<DungeonExitView>("TestExit"); FaceStation(); yield return null;` prompt → Kind `Revive`, Ok, `"Revive Player 2 at the shrine: [E]"`; `TryInteract()` → `WaitUntil(() => { _dungeon.TryGetPlayer(7UL, out DungeonPlayerEntry e); return e.Status == DungeonPlayerStatus.InDungeon; }, 3f)`; prompt ตอนนี้ = exit ปกติ `"Exit to home: [E] Extract"`; `TryInteract()` → `WaitUntil(() => _dungeon.LocalPlayerStatus == DungeonPlayerStatus.Extracted, 3f);` (จบ—syn 8 alive ยังอยู่ → run ยัง active); 
  3. `Interact_Altar_AfterBossDefeated_ShowsAwakenedPrompt_StillNotActionable` — `StartHost(); StartRun(); for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));` (floor 5); `ReplaceStation<DungeonFinaleAltarView>("TestAltar"); FaceStation(); yield return null;` ก่อนบอสตาย: prompt Text `"The royal altar is silent."`; `_dungeon.ServerMarkBossDefeated()`; `prompt = _interactor.RefreshPrompt()` → Kind FinaleAltar, Status NotActive, Text `"The royal altar hums, waiting for the royal blade."`, not actionable, `TryInteract()` false, ยัง floor 5 & active.


- [ ] **Step 3: เขียนเทสต์ที่ยังไม่ผ่าน — `CombatRunViewTests.cs`** (พอร์ต 47948; harness เหมือน `DungeonRunViewTests`: host + dungeon + `DungeonRunView` bind)
  Methods (2):
  1. `View_SpawnsPartViewsForDrops_HidesTaken_AndClears` — start host, `_dungeon.ServerStartRun(1, 777)`, wait `_runView.IsBuilt`; `Assert.AreEqual(0, _runView.PartViewCount)`; `int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.WaterCrabShell, 2, 1, new Vector3(301f, 0.3f, 2f));` yield → `Assert.AreEqual(1, _runView.PartViewCount)`; `Assert.IsTrue(_runView.TryGetPartView((ushort)dropId, out DungeonPartView view)); Assert.AreEqual((ushort)dropId, view.DropId); Assert.AreEqual(MonsterPartKind.WaterCrabShell, view.PartKind); Assert.AreEqual(2, view.Count); Assert.AreEqual("PartDrop_0", view.gameObject.name); Assert.IsNotNull(GameObject.Find("DungeonRun")); Assert.AreSame(GameObject.Find("DungeonRun").transform, view.transform.parent); Assert.IsTrue(view.gameObject.activeSelf);` `Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart((ushort)dropId, _manager.LocalClientId));` yield → `Assert.IsFalse(view.gameObject.activeSelf); Assert.AreEqual(1, _runView.PartViewCount, "Hidden views stay pooled.");` `ServerExtract` host → yield ×2 → `IsBuilt false; PartViewCount 0; GameObject.Find("PartDrop_0") == null;`
  2. `View_MonsterSpawnPoints_Order_IsCellThenSlot` — build run view (host+run+active 777, wait built); `DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(777, 1); List<Vector3> points = _runView.GetMonsterSpawnPoints(1); Assert.AreEqual(floor1.CellCount * DungeonRules.MonsterSpawnMarkerCount, points.Count);` `Vector3[] locals = { new Vector3(-2f, 0f, 2f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, -2f) };` loop cellIndex/slot: `expected = DungeonRules.CellCenter(1, cell.X, cell.Y) + locals[slot]`; compare x/z 0.05 & y 0.05; also floor 5: 3 points & point[0] = CellCenter(5,0,0) + (-2,0,2).

- [ ] **Step 4: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatHudTests -o TestResults/p7-hud-fail.xml` (Expected: compile error — `CombatHud` ไม่มี)

- [ ] **Step 5: แก้ `DungeonRunView.cs`, `DungeonInteractor.cs`, สร้าง `CombatHud.cs`, แก้ `PlayerCombat.cs` (HUD bind)**

ตาม Interfaces (Task 6) — ระวัง: `DungeonInteractor` ต้องอัปเดต `HitsBufferSize` เป็น 32 และ reset `_hitBody/_hitPart` ทุกครั้งใน `EvaluatePrompt`; `_hitAltar` ใช้ `ResolveFinaleAltarPrompt(inDungeon, floor, _manager.BossDefeated)`; `TryInteract` case `FinaleAltar` ยังไม่ต้องทำอะไร (ไม่ actionable); `CombatHud` ตั้งชื่อ canvas/panel/text ตรงตัว; `PlayerCombat` `OnDisable` unbind HUD ก่อน (null-safe)

- [ ] **Step 6: รันเทสต์เพื่อยืนยันผ่าน + เทสต์เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatHudTests -o TestResults/p7-hud-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatInteractorTests -o TestResults/p7-combat-interactor-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatRunViewTests -o TestResults/p7-combat-runview-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonInteractorTests -o TestResults/p7-interactor-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonRunViewTests -o TestResults/p7-runview-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonRulesTests -o TestResults/p7-dungeon-rules-pass2.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerCombatTests -o TestResults/p7-player-combat-pass3.xml`
Expected: PASS ทุกชุด (ใหม่ 9 + เดิมไม่พัง)

- [ ] **Step 7: Commit** — ข้าม (ไม่มี git)

---

### Task 7: ต่อฉาก `Coop_Test` + `CombatSceneTests` + full suite + ตรวจรับมือ 2 อินสแตนซ์

**Files:**
- Modify: `Assets/Editor/CoopTestSceneBuilder.cs` (แทรก block Plan 7 ต่อท้าย block lobby เท่านั้น)
- Test: `Assets/Tests/PlayMode/CombatSceneTests.cs` (พอร์ต 47949)
- Generated: `Assets/Scenes/Coop_Test.unity` (rebuild)

**Interfaces:**
- Consumes: ทุกอย่างจาก Task 1–6; `CoopTestSceneBuilder` เดิม (block Audio/Farm/Economy/Items/DayNight/Dungeon/Lobby), `MonsterCatalogBuilder`, `MonsterPrefabBuilder`, `CombatHud`, `LobbyBootstrap`/`LobbyManager`, `DungeonBootstrap`/`DungeonRunView`, `AudioBootstrap`/`AudioManager`/`AudioDirector` (ของ lusiO — แค่ตรวจว่ายังอยู่)
- Produces: ฉาก `Coop_Test.unity` มี GameObject `CombatHud` (`CombatHud` component) ; `NetworkManager.NetworkConfig.Prefabs` มี prefab มอน 4 ตัว (`Resources/Network/Monsters/Monster_*.prefab`) ลงทะเบียน ; prefab/asset มอน+part pickup ถูก build ทุกครั้งที่ rebuild ฉาก (`MonsterCatalogBuilder.Build()`, `MonsterPrefabBuilder.BuildAll()` ถูกเรียกจาก `CoopTestSceneBuilder`)

**block ที่ต้องแทรก (หลัง `lobbyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน `EditorSceneManager.MarkSceneDirty(scene);` — บรรทัดเดิมทุกบรรทัดคงไว้):**
```csharp
            // ---- Plan 7: Monsters, Combat, Downed & Revive ----
            MonsterCatalogBuilder.Build();
            MonsterPrefabBuilder.BuildAll();
            foreach (MonsterKind monsterKind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
            {
                GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.PrefabPathFor(monsterKind));
                if (monsterPrefab != null)
                {
                    networkManager.AddNetworkPrefab(monsterPrefab);
                }
                else
                {
                    Debug.LogError("[CoopTestSceneBuilder] Missing monster prefab for " + monsterKind);
                }
            }

            var combatHudGo = new GameObject("CombatHud");
            combatHudGo.AddComponent<CombatHud>();
```

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CombatSceneTests.cs`** (พอร์ต 47949; helper `WaitUntil`, `LoadCoopScene`, `StopHost`, `FlatDistance`, `FindInActiveScene` ลอกจาก `DungeonSceneTests`)

Methods (3):
1. `Scene_HasCombatWiring_WithoutHost` — โหลด `Coop_Test`: `CombatHud` ใน active scene (FindInActiveScene) ไม่ null, `transform.Find("CombatCanvas")` มี `Canvas` (`enabled == false`), `CombatCanvas/CombatPanel/{HpText,StateText}` เป็น `Text`, `BoundCombat == null`; `NetworkManager nm` = ตัวที่มี `LobbyBootstrap`/`DungeonBootstrap`; loop 4 kinds: `Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind))` ไม่ null และมี `NetworkPrefab` ใน `nm.NetworkConfig.Prefabs.Prefabs` ที่ `entry.Prefab == prefab`; `Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath)` ไม่ null; `nm.NetworkConfig.PlayerPrefab` มี `PlayerCombat` + `transform.Find("BodyPickup")` มี `DungeonBodyView` + `BoxCollider`; `Resources.Load<GameObject>("Network/DungeonManager")` มี `MonsterDirector`; `MonsterDatabase.Count == 4`; ของเดิมยังอยู่: `FindFirstObjectByType<FarmBootstrap>()`, `EconomyBootstrap`, `DayNightBootstrap`, `DungeonBootstrap`, `LobbyBootstrap`, `DungeonRunView`, `DungeonHud`, `PlayerHud`, `LobbyHud`, `AudioManager`, `AudioDirector` ไม่ null; `nm.GetComponent<AudioBootstrap>()` ไม่ null; `FindFirstObjectByType<MonsterDirector>() == null` (ยังไม่มี host).
2. `Host_InCoopScene_NightSpawnsMonsters_KillDropsPart_AndPickupAddsWeight` — start scene host แบบ legacy (`_session.StartHost(TestPort)`, รอ bootstrap active ครบเหมือน `DungeonSceneTests.StartSceneHost`); `cycle.ServerConfigureDayDuration(0.4f)`; wait `cycle.CurrentPhase == Night && dungeon.IsActive`; wait `director != null && director.IsBuilt?` → `yield return WaitUntil(() => director != null && director.MonsterCount == 25, 5f);` (director = `dungeon.GetComponent<MonsterDirector>()`); ตรวจ `runView.PartViewCount == 0`; หา slime ชั้น 1 จาก `director.FindMonster` loop (Floor == 1, Kind == ManaSlime); `PlayerCombat combat = player.GetComponent<PlayerCombat>(); PlayerInventory inventory = player.GetComponent<PlayerInventory>();` `CombatHud hud = FindInActiveScene<CombatHud>();` `yield return null;` `Assert.AreSame(combat, hud.BoundCombat); Assert.AreEqual("HP: 100/100", hud.HpText);` `Assert.IsTrue(slime.ServerApplyDamage(999f, host));` `yield return null;` `Assert.AreEqual(1, dungeon.PartCount);` `yield return WaitUntil(() => runView.PartViewCount == 1, 2f);` `int dropId = dungeon.GetPart(0).DropId; Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerPickupPart((ushort)dropId, host));` `Assert.That(inventory.MonsterPartCount, Is.InRange(1, 2)); Assert.That(inventory.Weight, Is.GreaterThanOrEqualTo(0.5f));` `Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerExtract(host));` yield ×2 → `dungeon.IsActive == false; director.MonsterCount == 0; cycle.CurrentPhase == Day; cycle.DayNumber == 2;` `yield return StopHost(session, nm);`
3. `Host_InCoopScene_SoloDeath_Wipes_ReturnsToLobby_StartFreshRound` — โหลดฉาก; `_nm = FindFirstObjectByType<NetworkManager>(); _session = _nm.GetComponent<NetworkSession>(); _nm.SetSingleton();` `Assert.IsTrue(_session.StartHost(TestPort, true));` wait `lobbyBootstrap.ActiveLobby` spawned & `lobby.Phase == Lobby` & bootstraps active & `NetworkPlayer` spawn; `LobbyManager lobby = lobbyBootstrap.ActiveLobby; lobby.ConfigureServer(0.2f);` `yield return WaitUntil(() => lobby.BoundCycle != null && lobby.BoundEconomy != null && lobby.BoundDungeon != null, 3f);` `Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());` `Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);` `cycle.ServerConfigureDayDuration(0.35f);` wait Night & dungeon active & `director.MonsterCount == 25`; `NetworkPlayer player = FindFirstObjectByType<NetworkPlayer>(); PlayerCombat combat = player.GetComponent<PlayerCombat>(); PlayerInventory inventory = player.GetComponent<PlayerInventory>();` `inventory.ServerAddRelic(1); inventory.ServerResetHp? no;` `LobbyHud lobbyHud = FindInActiveScene<LobbyHud>();` `Assert.AreEqual(100f, combat.ServerApplyDamage(1000f), 0.001f);` `yield return null;` `Assert.IsTrue(economy.IsGameOver); Assert.AreEqual(GameOverReason.Wipe, economy.GameOverReason); Assert.AreEqual(LobbyPhase.GameOver, lobby.Phase); Assert.AreEqual(GameOverReason.Wipe, lobby.GameOverReason); Assert.AreEqual("GAME OVER - Party wiped in the dungeon", lobbyHud.GameOverTitleText); Assert.IsTrue(lobbyHud.IsGameOverPanelVisible); Assert.IsFalse(dungeon.IsActive); Assert.AreEqual(0, inventory.RelicCount); Assert.IsTrue(cycle.IsPaused); Assert.AreEqual(0, director.MonsterCount);` wait `lobby.Phase == Lobby` (auto-return 0.2s, timeout 3s); `Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());` `Assert.AreEqual(2, lobby.RoundNumber); Assert.AreEqual(LobbyPhase.Playing, lobby.Phase); Assert.AreEqual(1, cycle.DayNumber); Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase); Assert.AreEqual(40, economy.Money); Assert.AreEqual(100f, combat.Hp, 0.001f); Assert.AreEqual(0, inventory.MonsterPartCount); Assert.AreEqual(0, inventory.RelicCount); Assert.AreEqual(ItemRules.MaxMana, inventory.Mana, 0.01f);` `cycle.ServerConfigureDayDuration(10f);` `yield return StopHost(session, nm);`

- [ ] **Step 2: รันเทสต์เพื่อให้แน่ใจว่าล้มเหลว**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatSceneTests -o TestResults/p7-scene-fail.xml`
Expected: FAIL — ฉากยังไม่มี `CombatHud`/monster prefab registration

- [ ] **Step 3: แทรก block Plan 7 ต่อท้าย `CoopTestSceneBuilder.cs` + rebuild prefab/ฉาก**

1. ตรวจ `unity status` → ต้อง PlayMode stopped, sceneDirty=false, ไม่มี instance ซ้อน
2. เรียกเมนู **ChromaDemo > Dungeon > Rebuild DungeonManager Prefab** (ให้ prefab มี `MonsterDirector` — จำเป็นเพราะ `CoopTestSceneBuilder` โหลด prefab เดิมถ้ามีอยู่) → **ChromaDemo > Combat > Rebuild Monster Catalog** → **ChromaDemo > Combat > Rebuild Monster Prefabs** → **ChromaDemo > Coop > Rebuild Coop_Test Scene** (หรือ `unity command` ถ้ามีคำสั่งเรียกเมนู)
3. ตรวจ `Assets/Resources/Network/DungeonManager.prefab` มี `MonsterDirector`; `Assets/Resources/Network/NetworkPlayer.prefab` มี `PlayerCombat` + `BodyPickup`; `Assets/Resources/Network/Monsters/*.prefab` 4 ไฟล์; `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab`; `Assets/Resources/Monsters/*.asset` 4 ไฟล์; `Assets/Scenes/Coop_Test.unity` มี `CombatHud`; ตรวจว่า `CoopTestSceneBuilder.cs` ยังมี block เสียง/เศรษฐกิจ/ไอเทม/ดันเจี้ยน/lobby ครบทุกบรรทัด + block Plan 7 ต่อท้าย

- [ ] **Step 4: รันเทสต์ใหม่ + scene tests เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CombatSceneTests -o TestResults/p7-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CoopSceneTests -o TestResults/p7-coop-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DayNightSceneTests -o TestResults/p7-daynight-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.EconomySceneTests -o TestResults/p7-economy-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.FarmSceneTests -o TestResults/p7-farm-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemSceneTests -o TestResults/p7-item-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonSceneTests -o TestResults/p7-dungeon-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbySceneTests -o TestResults/p7-lobby-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.AudioSceneTests -o TestResults/p7-audio-scene-pass.xml`
Expected: PASS ทุกชุด

- [ ] **Step 5: รัน full PlayMode suite**

ตรวจ `unity status` → Run: `unity test --mode PlayMode -o TestResults/plan7-full.xml`
Expected: **passed ทั้งหมด 0 failed ไม่มี skipped ในกลุ่มใหม่** — ไม่น้อยกว่า (จำนวน passed ล่าสุดก่อน Plan 7 เช่น 404/404 ตามรายงานล่าสุด) + **50** (ถ้าระหว่างทางมีเทสต์ของเพื่อนร่วมทีม/แก้ lobby เพิ่ม ให้ดูรายงานล่าสุดและยึด "ของเดิม + 50")

- [ ] **Step 6: ตรวจรับมือ 2 อินสแตนซ์ (host = Editor PlayMode, client = Windows build)**

เตรียม: ตรวจ `unity status` ว่าง → rebuild ฉาก/build Windows ใหม่จาก `Coop_Test` (Build Settings มี `Coop_Test` เป็นฉากแรก) → เปิด Editor + build
1. **Create Room + Join:** host กด Create Room → Lobby (นับ `Player 1 (Host) (You)`), client กด Join (127.0.0.1:7777) → เห็น 2 คน; host กด Start → เข้า Playing, `Day 1 03:30` เดิน, HUD: `PlayerHud` (มานา/ stamina/น้ำหนัก), `DungeonHud`, `CombatHud` มุมขวาบนแสดง `HP: 100/100` ทั้งสองฝั่ง
2. **เข้าดันเจี้ยน/มอนเกิด:** รอหมดวัน (หรือ host ปรับความยาววันสั้นผ่าน Inspector ถ้าจำเป็น) → ทั้งคู่ teleport ลงชั้น 1 ห้อง Entrance; เดินผ่านประตูไปห้อง Combat: เห็นมอน greybox (Mana Slime สีฟ้า) เดิน patrol ไป–กลับในห้อง; เดินเข้าใกล้ (~6 ม.) → มอนหันมาไล่ (Chase) แล้วเข้าใกล้ → หยุด face + windup สั้น ๆ แล้วกระโดดเข้าใส่ → HP ผู้เล่นลดลง 7 (Lv 2), Mana ลดลง 10 (Mana Bite); ถอยหนีออกไกล → มอนเลิกไล่ เดินกลับจุดเกิด (Return) แล้ว patrol ต่อ; ผู้เล่นยืนจุดเกิด Entrance ไม่ถูกมอนในห้องอื่นไล่
3. **ตีเบา/ดรอป/เก็บชิ้นส่วน:** เล็งมอน (`CombatHud.StateText` แสดง `Mana Slime Lv 2: HP 12/12`) → คลิกซ้ายตีเบา 6 ดาเมจ (StateText ขึ้น `HP 6/12`) → ตีอีกที → มอนตายและหายไป, `MonsterDied` → เกิด pickup ชิ้นส่วน (Mana Slime Gel) ในห้อง; เดินไปเล็ง pickup → prompt `"Take Mana Slime Gel xN (.. kg): [E]"` → กด E → `PlayerHud` น้ำหนักเพิ่ม (0.5 kg ต่อชิ้น), prompt หาย; ลองเก็บจนน้ำหนักเกิน → prompt `"Monster part: Too heavy (carry x/y)"` กด E ไม่ได้
4. **ต่อสู้กับมอนเลเวลสูง/บอส (host+client ลงลึก):** ทั้งคู่เดินลงบันไดถึงชั้น 4: เจอ Storm Bird (Lv 8, Gust Bolt 12) และ Water Crab (Lv 8, น้ำพ่นกรวย 14, 35 HP = ตีเบา 6 ที) — เลือกสู้/หนีได้; ลงชั้น 5: ห้องบอสมี `Royal Warden` (Lv 10, HP ยาว) — ยืนไกล 5 ม. โดน Blood Nova 28.5, เข้าใกล้ 2.5 ม. โดน Royal Slam 19; ช่วยกันตีจนบอสตาย → มี Warden Crown Shard ดรอป; เดินไปเล็งแท่น Altar → prompt `"The royal altar hums, waiting for the royal blade."` (ยังกดไม่ได้ — Plan 8)
5. **ตาย–ร่าง–แบก–ชุบ (2 คน):** ให้ client (Player 2) ยืนให้มอนตีจน HP 0 → client: เมาส์หลุด/บังคับไม่ได้, `CombatHud.StateText` = `"You are down - a teammate must carry you to the Floor 1 exit"`, `DungeonHud` Status = `Down`; host (Player 1) เดินไปเล็งร่าง Player 2 → prompt `"Carry Player 2's body: [E]"` → กด E → ร่างถูกลากตาม host (เห็นตัว Player 2 ลากอยู่ข้างหลัง), `CombatHud.StateText` host = `"Carrying Player 2's body - [E] Drop"`, host เดินช้าลง (0.65x), ตีไม่ได้; host กด E วางร่าง (เล็งที่ว่าง/ไม่ได้เล็ง interactable) → ร่างอยู่กับที่, prompt กลับปกติ; host แบกใหม่แล้วเดินขึ้นบันไดถึงชั้น 1 (ร่างตามข้ามชั้น) → ไปที่ Exit → prompt `"Revive Player 2 at the shrine: [E]"` → กด E → Player 2 ฟื้น (HP 50/100), ควบคุมได้, อยู่ข้าง Exit, ของในตัว ( relic/part/gear ที่เก็บไว้) ยังครบ; host ยังไม่ได้ออก — host กด E ที่ Exit อีกครั้งเพื่อ Extract ได้
6. **ทิ้งร่าง (มือเปล่า):** ให้ Player 2 ตายเป็นร่างอีกรอบ (เก็บของบางอย่างไว้), host ไม่แบก ไปกด Exit Extract เอง → ทั้งคู่จบวัน → วันถัดไป Player 2 อยู่ที่บ้าน มือเปล่า (`PlayerHud` น้ำหนัก 0, ไม่มี relic/part/potion; bag level เดิมถ้าอัปไว้), host ของยังอยู่
7. **ไวป์ (เล่นคนเดียวหรือทั้งคู่ตาย):** ทดสอบแบบ 2 คน: ให้ทั้งคู่ตายพร้อมกัน (ไม่เหลือใคร InDungeon) → ทั้งสองฝั่งเห็น GameOverPanel `GAME OVER - Party wiped in the dungeon` (client เห็น `Returning to Lobby...`, host มีปุ่ม Return to Lobby) → รอ 5 วิ/กด Return to Lobby → กลับ Lobby รายชื่อ 2 คน; host กด Start → รอบใหม่สะอาด (`Day 1`, Money 40, HP 100/100 ทั้งคู่, กระเป๋าว่าง, อยู่จุด lobby); ทดสอบ solo: host สร้างห้องคนเดียว Start → ลงดันแล้วตาย → ไวป์ทันที → overlay เดียวกัน → Return to Lobby → Start ได้รอบใหม่; ตรวจว่าไม่มียึดนา (ฉากนาไม่ถูก seize) และไม่มี error ใน Player.log/Editor Console (ยกเว้น warning ที่ตั้งใจ)
8. **Quit/Leave:** client กด Leave/Quit → host เล่นต่อได้; host Leave → กลับ Main menu สร้างห้องใหม่ได้
9. **บันทึกผล:** จดผลลงท้าย `docs/superpowers/plans/2026-12-15-monsters-combat-revive-boss.md` (หรือรายงานส่งกลับ) พร้อมชื่อไฟล์ XML ของ full suite + หมายเหตุ/ข้อจำกัด

---

## ข้อเสนอ/สิ่งที่ต้องตัดสินใจ (สรุปสำหรับเจ้าของเกม)

1. **ไวป์ทำอะไร (สำคัญ):** GDD §5.2 เขียนว่า "ทุกคนตายพร้อมกัน = ไวป์ → ล้างเซฟทั้งเกม เริ่มใหม่ตั้งแต่ต้น" ยังไม่มีระบบเซฟ (Plan 9) แผนนี้จึงเลือก **ตัวเลือก A (แนะนำ):** ไวป์ → `EconomyManager.ServerTriggerWipe()` → `GameOverReason.Wipe` → overlay `"GAME OVER - Party wiped in the dungeon"` → auto-return 5 วิ หรือ host กด Return to Lobby → host กด Start → `ServerStartRound` รีเซ็ตทุกอย่าง (เงิน 40/Day 1/นา/ของ/HP) = "เริ่มใหม่ตั้งแต่ต้น" ในหน่วยความจำ; Plan 9 จะให้ลบ/รีเซ็ตไฟล์เซฟเมื่อ reason = Wipe. **ตัวเลือก B:** ไวป์ → ข้าม overlay รีเซ็ตทันทีกลับ Lobby (เร็วแต่ไม่มีจังหวะเห็นผล). **ตัวเลือก C:** รอ Plan 9 ทำ "ลบเซฟ + โหลดเกมใหม่ทั้งเกม" จริง ๆ. เล่นคนเดียวตาย = ไวป์อัตโนมัติในทุกตัวเลือก
2. **คีย์ควบคุม:** ตีเบา = **คลิกซ้าย (LMB)** (เฉพาะตอน cursor ล็อก; ชนกับ FPC relock เฉพาะตอน cursor หลุด), วางร่าง = **R** (ว่างหลัง Plan 6.5 เลิกใช้ restart), เก็บ/แบก/ชุบ = **E** เดิม, ของผู้เล่น ranged ยังไม่มี — ยืนยันคีย์/ยืนยันว่าไม่ต้องการปุ่มแยกสำหรับ "ทิ้งร่าง"
3. **มอน/บอส:** 4 ชนิด (Mana Slime / Storm Bird / Water Crab / Royal Warden) ตัวเลขตามตารางใน Global Constraints; ชื่อเป็นอังกฤษ (ฟอนต์ `LegacyRuntime.ttf` ไม่มีไทย); ชั้น 5 มีบอสตัวเดียว + แท่นยังไม่ actionable หลังบอสตาย (Plan 8 ทำดาบราชวงศ์/ตอนจบ) — ยืนยันตัวเลขความยาก (ตีเบา 6, slime Lv2 12HP = 2 ที, crab Lv8 35HP = 6 ที, boss 120HP = 20 ที) และจำนวน 25 ตัว/run
4. **ชิ้นส่วนมอน:** ดรอปเป็น pickup ในโลกต้องกด E เก็บ (ไม่ auto-loot) เพื่อให้น้ำหนัก/ความจุมีความหมาย; น้ำหนัก 0.5 / 0.25 / 0.8 / 1.5 kg; ยังไม่มีราคาขาย/สูตรคราฟต์ (Plan 8)
5. **ทิ้งร่าง/ไวป์ กับของในตัว:** ทิ้งร่าง → `ServerDropAllCarried` ล้าง gear/relic/part/potion แต่คง bag level (อัปเกรดถาวร) + mana/stamina; ไวป์ → รีเซ็ตกระเป๋าทั้งหมดรวม bag level เป็นค่าเริ่มต้น (เหมือน Plan 6.5 ServerStartRound); ชุบที่แท่น = ของครบ + HP 50/100 — ยืนยันว่า bag level ควรคงหรือหายเมื่อทิ้งร่าง/ไวป์
6. **มอนเดินชนเสา/กำแพง:** greybox ยังไม่มี NavMesh — มอนเดินตรงไปหาเป้าและถูกจำกัดด้วย leash รัศมี 5.5 ม. รอบจุดเกิด (ไม่ไล่ข้ามห้อง) — ยืนยันรับได้สำหรับรอบคล่าว (Plan 10 ค่อยใส่ nav/แอนิเมชัน)
7. **ทดสอบหลายคนในโปรเซสเดียว:** แผนนี้เพิ่ม `DungeonManager.ServerAddTestParticipant(ulong)` (server-only, ไม่มี RPC) เพื่อทดสอบร่าง/แบก/ชุบ/ไวป์แบบ 2–3 คนใน PlayMode; การเล่นจริง 2 อินสแตนซ์ยังตรวจมือตาม Task 7 — ยืนยัน seam นี้โอเค (อีกทางคือทดสอบหลายคนเฉพาะมือ)

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §4 (ต่อสู้ระยะประชิด 2–3 ทีตายกับมอนเวลต่ำ/มอนเวลสูงเลือกสู้หรือหนี) → Task 1 (stats/skills), Task 5 (AI/ดาเมจ/melee), Task 7 (manual ข้อ 2–4); §5.2 (ตายรายคน→ร่าง/ของไม่หาย, แบกไปทางออกชั้น 1→ชุบพร้อมของ, ทิ้งร่าง→ฟื้นที่บ้านมือเปล่า, ทุกคนตาย=ไวป์, เล่นคนเดียวตาย=ไวป์) → Task 3 (`ServerMarkDead`/`ServerPickupBody`/`ServerDropBody`/`ServerReviveCarriedBody`/`TryFinishRun`/`HandleWipe`/`MarkBodyAbandoned`), Task 4 (`PlayerCombat` HP/downed/carry follow), Task 6 (prompts/Interactor/HUD), Task 7 (manual ข้อ 5–7); §5.3 (มอนมีสกิลเฉพาะตัว—hook คราฟต์ Plan 8) → Task 1/5; §5.3.1 (น้ำหนัก/Stamina) → Task 2 (`MonsterPartsWeight` เข้า `Weight`) + Task 4 (`SpeedMultiplier` ตอนแบก); §5.5 (MonsterLevel 2/4/6/8/10, ชั้น 5 ด่านทำมือ+แท่น) → Task 1/3/5 (`MonsterLevelForFloor`, บอส `Royal Warden`, `BossDefeated` + altar prompt), Task 7 (manual ข้อ 4); §5.8 (ทำคล่าว+แยกข้อมูล SO) → Task 1 (`MonsterDefinition`/`MonsterDatabase`/`MonsterCatalogBuilder`), Task 5 (`MonsterPrefabBuilder` greybox); hook Plan 6 (`ServerMarkDead`, `GetMonsterSpawnPoints`, `MonsterLevelForFloor`, `RarityForFloor` ใช้ต่อ Plan 8, `TryFinishRun` ไวป์) → Task 3/5; hook Plan 6.5 (`GameOverReason.Wipe`, `LobbyManager.EnterGameOver`, `LobbyRules.FormatGameOverTitle`, reset ผ่าน `ServerStartRound`) → Task 3; ข้อควรระวังทีม (ไม่แตะ `Audio/*`, `CoopTestSceneBuilder` append-only, ตรวจ editor ว่าง, unity CLI) → Global Constraints + Task 7; automated tests + ตรวจรับ 2 อินสแตนซ์ + ข้อเสนอประสานทีม (Dr.animal prefab มอน/boss, lusiO เสียงต่อสู้/มอน/บอส) → Task 1–7 + หัวข้อ "ข้อเสนอประสานทีม"
- **ตัวเลข tests:** ใหม่ 12 (T1: 6+6) + 5 (T2) + 11 (T3: 7+4) + 4 (T4) + 6 (T5) + 9 (T6: 4+3+2) + 3 (T7) = **50 methods**; แก้เทสต์เดิม 1 method (`DungeonManagerHostTests.Host_MarkDead_...` → `Host_MarkDead_SoloPlayer_BecomesBody_AndWipes`, ไม่นับเป็นของใหม่) — คาดหวัง passed เดิม (404 ณ รายงานล่าสุด) + 50
- **Step scan:** ทุก task มี test-first → fail → implement (signature/อัลกอริทึม/ค่า pinned) → pass → (ข้าม commit เพราะไม่มี git); ไม่มี "TBD/handle edge cases"; ระบุไฟล์/ชื่อเมธอด/field/ข้อความ/ค่าเริ่มต้น/พอร์ต/คำสั่งรันครบ
- **Type consistency:** `MonsterKind/SkillKind/AiState/PartKind/AttackResult`, `CarriedMonsterPart`, `DungeonPartEntry`, `DungeonPartView`, `DungeonBodyView`, `CombatRules`, `MonsterRules`, `MonsterDefinition`, `MonsterDatabase`, `MonsterAgent`, `MonsterDirector`, `PlayerCombat`, `CombatHud` ใช้ชื่อ/ชนิดเดียวตลอด; `DungeonPlayerStatus.Body`/`DungeonPlayerEntry.CarrierClientId`/`NoCarrier` ใช้ตรงกันทุก task; event names (`BossDefeatedEvent`, `PlayerLeftBehind`, `WipeStarted`, `MonsterDied`, `AttackPerformed`, `Damaged/Died/AttackStarted/AttackHit`, `DamageTaken/Died/Revived`, `PartDropAdded/PartTaken`, `PlayerDowned/PlayerRevived/BodyPickedUp/BodyDropped`) ตรงกันระหว่าง Task 1/3/4/5/6/7 และหัวข้อประสานทีม; แก้ count ที่ Task 6 Interfaces ให้เป็น 9 methods/3+4+2 และยอดรวม 50 สม่ำเสมอ (ในขั้น implement ให้ใช้ 50 เป็นเกณฑ์)
- **Review Focus:** ครบ 5 ข้อ แต่ละข้อมีเทสต์ใน task ที่เป็นเจ้าของโค้ด (ดูรายการในหัวข้อ Review Focus) และมี manual acceptance ใน Task 7 รองรับ 2 อินสแตนซ์
- **Proportion:** แผนเน้น signature/ค่า/อัลกอริทึม ที่ตัดสินไม่ได้ + test assertions; ไม่เขียน body เต็มของทุกเมธอด (เหลือให้ implementer เขียนตาม signature + pinned algorithm)

---

## ผลการ implement (2026-12-15, Native execution — บันทึกโดยผู้ implement)

- **สถานะ:** ทำครบ Task 1–7 ตามแผน (TDD: RED→GREEN ทุก task) — ไม่มี git จึงข้าม commit; สำรองก่อนเริ่มที่ `Backups/2026-12-15-pre-plan7/`; ledger: `.superpowers/sdd/2026-12-15-monsters-combat-revive-boss/progress.md`
- **Full PlayMode suite (GUI Editor pipeline, Unity 6000.3.30f1):** **total=458 passed=458 failed=0 skipped=0** (407 baseline + 51 test methods ใหม่; log `Backups/test-logs/plan7-full-212502.log`)
  - เหตุที่ใหม่ 51 (ไม่ใช่ 50): `DungeonBodyReviveTests` มี 8 methods ตามรายการในแผน (หัวข้อแผนเขียน 7 คลาดเคลื่อน)
  - แก้เทสต์เดิม 1 method: `DungeonManagerHostTests.Host_MarkDead_EndsNightWhenAllOut_AndTeleportsHome` → `Host_MarkDead_SoloPlayer_BecomesBody_AndWipes` (นับรวมใน 458 แล้ว)；`DungeonHudTests` เดิมผ่านโดยไม่แก้
- **ไฟล์ใหม่ (runtime):** `Assets/Scripts/Combat/{CombatTypes,CombatRules,MonsterRules,MonsterDefinition,MonsterDatabase,PlayerCombat,MonsterAgent,MonsterDirector,DungeonBodyView,DungeonPartView,CombatHud}.cs`
- **ไฟล์ใหม่ (editor):** `Assets/Editor/{MonsterCatalogBuilder,MonsterPrefabBuilder}.cs`
- **ไฟล์ใหม่ (tests):** `Assets/Tests/PlayMode/{CombatRulesTests,MonsterRulesTests,PlayerInventoryCombatTests,DungeonBodyReviveTests,DungeonWipeTests,PlayerCombatTests,MonsterDirectorTests,CombatHudTests,CombatInteractorTests,CombatRunViewTests,CombatSceneTests}.cs`
- **ไฟล์แก้ (runtime):** `Dungeon/{DungeonTypes,DungeonRules,DungeonManager,DungeonInteractor,DungeonRunView}.cs`, `Items/PlayerInventory.cs`, `Economy/{EconomyTypes,EconomyRules,EconomyManager}.cs`, `Lobby/{LobbyRules,LobbyManager}.cs`, `Player/FirstPersonController.cs` (additive `SpeedMultiplier`)
- **ไฟล์แก้ (editor):** `NetworkPlayerPrefabBuilder.cs` (เพิ่ม `PlayerCombat` + ลูก `BodyPickup`), `DungeonManagerPrefabBuilder.cs` (เพิ่ม `MonsterDirector`), `CoopTestSceneBuilder.cs` (แทรก block Plan 7 ต่อท้าย — +38 บรรทัด, 0 บรรทัดเดิมถูกแก้)
- **ไฟล์ที่เพื่อนร่วมทีมเป็นเจ้าของ:** `Assets/Scripts/Audio/*` และ `Assets/Editor/AudioNetPrefabBuilder.cs` ไม่ถูกแก้ (byte-identical กับ backup)
- **Generated by builders:** `Assets/Resources/Monsters/*.asset` (4), `Assets/Resources/Network/Monsters/Monster_*.prefab` (4), `Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab`, `Assets/Materials/Monsters/*.mat` (5), `Assets/Resources/Network/NetworkPlayer.prefab`, `Assets/Resources/Network/DungeonManager.prefab`, `Assets/Scenes/Coop_Test.unity`, `Assets/DefaultNetworkPrefabs.asset` (NGO shared list + monster prefabs)
- **บันทึกการตัดสินใจระหว่างทาง (rulings):** ดู ledger — สรุป: แก้ test defect ในแผนหลายจุด (assertion กลับด้าน/ค่า boundary/synthetic picker เป็นร่าง/ลำดับ StartRun/预期 enum จาก bool) โดยไม่เปลี่ยน implementation; แก้บั๊ก AI patrol-return ping-pong ด้วย `_engaged`; HUD look-target วัดกรวยบนระนาบ XZ; block Plan 7 link `DefaultNetworkPrefabs.asset` เข้า `NetworkConfig.Prefabs.NetworkPrefabsLists`; เทสต์ scene จัดการ stale `NetworkManager` ใน DontDestroyOnLoad และเลี่ยง race กับ auto-return 0.2 วิ
- **สิ่งที่ยังไม่ได้ทำโดย executor:** ตรวจรับมือ 2 อินสแตนซ์ (Task 7 Step 6) เป็นงาน interactive — ต้อง rebuild Windows player (build เดิมใน `Builds/Windows` ยังเป็นของก่อน Plan 7) แล้วทำตาม checklist Step 6

### เพิ่มเติม 2026-12-15 ( 변경คีย์วางร่าง R → E ตามคำขอเจ้าของเกม)

- **คีย์วางร่างเปลี่ยนจาก R เป็น E:** ขณะแบกอยู่ (IsCarryingBodyLocal / DungeonManager.IsCarryingBody(localId)) การกด E ใน DungeonInteractor ทำงานตามบริบท:
  - เล็ง interactable ที่ actionable (Exit ชั้น 1 → "Revive Player N at the shrine: [E]", relic, part pickup, stairs, vendor) → E ทำ interact นั้นตามเดิม (ไม่วางร่าง; การเก็บ part/relic ระหว่างแบกจึงคงพฤติกรรมเดิม และ Exit ชั้น 1 ยังชุบตามเดิม)
  - **ไม่เล็ง interactable ใด ๆ** (prompt ไม่มี target — เช่นเล็งที่ว่าง/ผนัง/พื้น) → E ส่ง RequestDropBody() → วางร่างที่เท้าคนแบก
  - เล็ง interactable ที่ **non-actionable** (เช่น part หนักเกินไป, Exit ชั้น ≠ 1, ร่างอื่นตอนแบกอยู่) → E ไม่ทำอะไร (ไม่วางร่าง) — กันการวางร่างพลาดโดยไม่ตั้งใจ
- **เอา R ออกทั้งหมด:** ลบ _dropBodyAction (<Keyboard>/r) ออกจาก PlayerCombat (เหลือเฉพาะ LMB ตีเบา); คง PlayerCombat.RequestDropBody() และ DungeonManager.RequestDropBody()/ServerDropBody() ไว้เหมือนเดิม; ข้อความ hint เปลี่ยนเป็น "Carrying Player {n}'s body - [E] Drop" (CombatRules.CarryHintText → CombatHud.StateText)
- **เทสต์ที่อัปเดต:** CombatRulesTests (hint text), CombatHudTests (hint text), เพิ่ม CombatInteractorTests.Interact_DropBody_WithE_ContextRules (กด E จริงตอนเล็งที่ว่าง = วางร่าง; E เก็บ part ระหว่างแบก = ไม่วาง; เล็ง part หนักเกิน = ไม่วาง; กด E ที่ Exit ชั้น 1 ระหว่างแบก = ชุบ) — full PlayMode suite: **459/459 passed, 0 failed** (log Backups/test-logs/p7-edrop-full-224929.log); Windows player rebuild ผ่าน unity command build run --target StandaloneWindows64 --output-path Builds/Windows/MidnightHarvest.exe (ดู buildId ใน ledger)