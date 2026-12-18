# Crafting, Full Item Skills & Royal Blade Ending (Midnight Harvest — Plan 8) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** เพิ่มลูป "ดันเจี้ยน → คราฟต์ → ทำนาเก่งขึ้น" ให้ครบ: โต๊ะทำงานที่บ้าน (กด E → เลือกสูตร → คราฟต์ไอเทม/ปุ๋ย/ยาจากชิ้นส่วนมอน + ข้าว, server-authoritative), ไอเทมจากมอน 3 ชิ้นที่ได้ "สกิลบางส่วนของมอน", สกิลไอเทมเต็มรูปแบบของคทาพายุ/ไอเทมพ่นน้ำ/แหวนรากน้ำ (ส่งผลเป็นบริเวณถึงเพื่อนร่วมทีมและมอน + แปรรูปชิ้นส่วนมอนเป็นปุ๋ยผ่าน `FarmManager.ServerAddFertilizer`), และตอนจบซ่อน: หลังบอสชั้น 5 ตาย แท่น Altar interact ได้ → รับดาบราชวงศ์ → ending state ที่ sync host/client + แสดงผลผ่าน Lobby + รีเซ็ตได้

**Architecture:** แยก "ข้อมูล" (SO: `RecipeDefinition` ใน `Resources/Crafting/Recipes`, `ItemDefinition` ใหม่ใน `Resources/CraftedItems` — ไม่แตะ asset เดิมใน `Resources/Items`) และ "กติกา" (`CraftTypes`/`CraftRules`/`RecipeDatabase`/`EndingTypes`/`EndingRules` + ส่วนเพิ่มใน `ItemRules`/`DungeonRules` แบบ static C# ล้วน ทดสอบได้ไม่ต้องรันเน็ตเวิร์ก) ออกจาก "สถานะบนเน็ตเวิร์ก" ที่มีอยู่แล้ว: การคราฟต์และสกิลบริเวณเป็น partial class ใหม่ของ `PlayerInventory` (`PlayerInventoryCrafting.cs`, `PlayerInventorySkills.cs`) — server-only ผ่าน `[ServerRpc]` เหมือนเดิม; `MonsterAgent.ServerApplySlow` เพิ่ม slow/soak/root ฝั่ง server; ending state อยู่ใน `DungeonManager` (`_ending`, `_endingHolder` + `EndingReached` event) และ `LobbyManager` (`LobbyPhase.Ending = 3`, `_ending`, `_endingHolderNumber`, `EndingShown`) + แสดงผลใน `LobbyHud` (`EndingPanel`) — **ไม่ต้องแก้ `NetworkPlayer.prefab` / `DungeonManager.prefab` / ฉาก `Coop_Test.unity` เลย**. โต๊ะทำงานและแท่นราชวงศ์ (เมื่อต้องใช้แทนแท่นเดิม) เป็น prefab ของระบบในโฟลเดอร์แยก (`Resources/Crafting/CraftingTable.prefab`, `Resources/Ending/RoyalAltar.prefab`) ที่มี interaction/HUD อยู่ในตัวมันเอง (ผู้ใช้ลากวางเองในฉากตาม Placement Checklist)

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่ ไม่แก้ asmdef** (ไม่ใช้ `Unity.Collections`)

**Spec:** `C:\Users\vorvo\AppData\Roaming\CindyGlobal\owners\10b9d9ac004da0020f71\bots\cindy-default\workspace\docs\chromademo-design.md` — §1 (§ตอนจบซ่อน), §4 ตารางคราฟต์ที่บ้าน/ไอเทมสกิล/โทนภาพ, §5.3 ระบบไอเทม (ไอเทมจากมอน = คราฟต์จากชิ้นส่วนมอนแล้วได้สกิลบางส่วนของมอน; สกิลโดนเพื่อนได้; สกิลใช้กับนาได้: พายุ/พ่นน้ำ/แปรรูปชิ้นส่วนมอนเป็นปุ๋ย), §5.4 มานา, §5.5 ดันเจี้ยน (ชั้น 5 + ตอนจบซ่อน: ดาบราชวงศ์), §5.6 งานนา (ปุ๋ย = โตทันที + ผลผลิต +50%), §5.8 ทำคล่าว ๆ ก่อน/แยกข้อมูลเป็น SO, §7 ตัวเลขที่ผู้ออกแบบตัดสินใจเอง + "จุดต่อยอดกับ Plan 8" ใน `docs/superpowers/plans/2026-12-15-farming.md`, `2026-12-15-economy-tax.md`, `2026-12-15-items-mana-weight-stamina.md`, `2026-12-15-dungeon.md`, `2026-12-15-lobby-round-reset.md`, `2026-12-15-monsters-combat-revive-boss.md`

**ขอบเขตแผนนี้ (Plan 8 เท่านั้น — เขียนเฉพาะไฟล์แผนนี้ ยังไม่ implement):**
1. ระบบคราฟต์ที่โต๊ะทำงาน: `RecipeDefinition` (SO) 6 สูตร + `CraftRules` + `PlayerInventory.ServerCraft`/`RequestCraft` (server-authoritative) + `CraftingTableView`/`CraftingStationController`/`CraftingHud` + prefab `CraftingTable.prefab`
2. ไอเทมจากมอน 3 ชิ้น (`slime_gel_charm`, `storm_feather_charm`, `water_crab_charm`) — คราฟต์จากชิ้นส่วนมอนแล้วได้สกิลบางส่วนของ Mana Slime / Storm Bird / Water Crab (`ManaSiphon`, `GustBurst`, `CompostParts`)
3. สกิลไอเทมเต็มรูปแบบ: Storm Staff (`HarvestAll` → เก็บข้าวทุกแปลงสุก + ลมกระโชกผลัก/รีด Stamina เพื่อน + ดาเมจมอนในรัศมี), Water Sprayer (`WaterAll` → รดน้ำทุกแปลงที่หว่าน + พ่นหมอกผลัก/รีด Stamina เพื่อน + มอนโดน "Soak" ช้าลง), Mana Root Ring (`WaterNearbyPulse` → รดน้ำاطرอบตัวเหมือนเดิม + รากจับมอนช้าลง + ฉุด Stamina เพื่อนในรัศมี) — "สกิลโดนเพื่อนได้" ตาม GDD; `CompostParts` (Water Crab Charm) = แปรรูปชิ้นส่วนมอนเป็นปุ๋ยผ่าน `FarmManager.ServerAddFertilizer`
4. ดาบราชวงศ์/ตอนจบซ่อน: `GameEnding` + `DungeonManager.ServerClaimRoyalBlade`/`RequestClaimRoyalBlade` + `DungeonRules.ResolveFinaleAltarPrompt(..., GameEnding)` 4-arg + `DungeonInteractor` case `FinaleAltar` + `LobbyPhase.Ending` + `LobbyManager` ending state + `LobbyHud` `EndingPanel` + prefab `RoyalAltar.prefab` (สำรองสำหรับห้องชั้น 5 งานศิลป์ใหม่)
5. HUD/ข้อความขั้นต่ำ (`CraftingHud`, `EndingPanel`, prompt ต่าง ๆ), hooks ต่อ Plan 9 (เซฟ/โหลด) + Plan 10, ข้อเสนอประสานทีม (lusiO: เสียง + `PlaybackEnabled` default false; Dr.animal: placement/prefab ศิลป์)
6. tests ใหม่ **33 methods** + แก้เทสต์เดิม **1 method** (`CombatInteractorTests.Interact_Altar_AfterBossDefeated_ShowsAwakenedPrompt_StillNotActionable` → เขียนใหม่) + Placement Checklist

**ไม่อยู่ในแผนนี้:** เซฟ/โหลดจริง (Plan 9), HUD/เมนูเต็มรูปแบบ/ปุ่มคลิกเมนูหลัก/โมเดล low-poly จริง/เสียง/เอฟเฟกต์ภาพ/สมดุลสุดท้าย (Plan 10), แก้ฉาก `Coop_Test.unity`/prefab ศิลป์/asset เดิม (โหมด A — ผู้ใช้วางเอง), ระบบซื้อขายสูตร/ร้านคราฟต์, อาวุธดาบราชวงศ์เป็นไอเทมตี (ending เป็น state + ผู้ถือ), PvP damage (สกิลเพื่อนไม่ทำ HP/dmgt — ดูข้อเสนอ), NavMesh, dedicated server/Relay

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- **ห้ามเพิ่ม package** และห้ามแก้ `Packages/manifest.json`; ห้ามแก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests` — มี `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `UnityEngine.UI`, `Unity.InputSystem`, `Unity.InputSystem.TestFramework` อยู่แล้ว) — ห้ามใช้ `Unity.Collections`
- **⚠️ โหมดการทำงาน "แบบ A" (สำคัญที่สุด — ผู้ใช้เป็นเจ้าของฉากและงานศิลป์เอง ทีมทำแค่ระบบ scripts/data/tests):**
  - **ห้ามแตะ/ห้าม rebuild/ห้ามแก้มือ/ห้ามรัน builder ที่ regenerate:** `Assets/Scenes/Coop_Test.unity`, `Assets/Scenes/Phase1_Test.unity`, `Assets/Scenes/Art/*`, `Assets/Art/**`, `Assets/Resources/Dungeon/Rooms/*.prefab` (รวม `Room_Finale.prefab`, `MonsterPartPickup.prefab`, `RelicPickup.prefab`), `Assets/Resources/Network/Monsters/*.prefab`, `Assets/Resources/Items/*.asset` (3 ไฟล์เดิม), `Assets/Resources/Monsters/*.asset`; **ห้ามแก้ `Assets/Editor/CoopTestSceneBuilder.cs`** และห้ามรันเมนู `ChromaDemo/Coop/Rebuild Coop_Test Scene`, `DungeonRoomBuilder`, `BarnPrefabBuilder`, `FencePrefabBuilder`, `MonsterPrefabBuilder`, `ItemCatalogBuilder`, `ItemAreaBuilder`, `FarmAreaBuilder`, `EconomyAreaBuilder`, `DungeonRoomEnvironmentBuilder` ฯลฯ
  - **ห้าม rebuild prefab เดิมด้วย:** ไม่แก้ `NetworkPlayerPrefabBuilder.cs`, `DungeonManagerPrefabBuilder.cs`, `ItemCatalogBuilder.cs` และไม่รันเมนู rebuild ของ prefab เหล่านั้น — แผนนี้ออกแบบให้ **ไม่ต้องเพิ่ม component บน `NetworkPlayer.prefab`/`DungeonManager.prefab` เลย** (ใช้ partial class ของ `PlayerInventory`, `LobbyHud`/`DungeonManager` ที่อยู่ในสคริปต์เดิม และ prefab ของระบบใหม่แยกโฟลเดอร์)
  - **object ที่ต้องมีในฉาก (โต๊ะคราฟต์ / แท่นดาบราชวงศ์):** สร้างเป็น prefab ใหม่ของระบบในโฟลเดอร์แยกเท่านั้น: `Assets/Resources/Crafting/CraftingTable.prefab` และ `Assets/Resources/Ending/RoyalAltar.prefab` (builder ใหม่ `Assets/Editor/Plan8PrefabBuilder.cs` เมนู `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs` — แตะเฉพาะ 2 prefab นี้ + material ใหม่ 2 ไฟล์ใน `Assets/Materials/Crafting|Ending/`); **ผู้ใช้ลาก prefab วางเองในฉากตาม Placement Checklist** (ดูหัวข้อ "Placement Checklist / Contract (โหมด A)")
  - ระบบต้องทำงานได้เมื่อ object มีอยู่ในฉาก และ **ไม่พังเมื่อยังไม่มี** (ไม่มี table → ไม่มี prompt/ไม่มี error; `ServerCraft` ยังเรียกได้ผ่าน API/เทสต์; ไม่มี Altar ในห้อง → prompt None)
  - tests ใหม่สร้างฉาก/object ของตัวเองได้ตามปกติ (spawn prefab ในเทสต์, `new GameObject` + `AddComponent`, scene ชั่วคราว) — ห้ามเทสต์ใหม่ไปพึ่ง object ที่ผู้ใช้วางใน `Coop_Test` (เช่น ห้าม assert ว่า `Coop_Test` มี `CraftingTable`)
- **ห้ามแตะไฟล์ของเพื่อนร่วมทีม (เสียง):** ห้ามแก้/ย้าย/ลบทุกไฟล์ใน `Assets/Scripts/Audio/` และ `Assets/Editor/AudioNetPrefabBuilder.cs` (`AudioSettingsStore.PlaybackEnabled` default = false — ห้ามเปลี่ยน default; แผนนี้ไม่เพิ่ม `SfxId`)
- **Server-authoritative (host-authoritative):**
  - คราฟต์: client ส่งเจตนาผ่าน `PlayerInventory.RequestCraft(string recipeId)` → `[ServerRpc] RequestCraftServerRpc(int recipeIndex)` (RequireOwnership = true = เจ้าของตัวละครเท่านั้น); server ตรวจ/หัก/เพิ่มผ่าน `ServerCraft`/`ServerCraftByIndex`; ไม่มี ClientRpc เปลี่ยนสถานะ; ไม่มีคีย์ลัดฝั่ง client
  - สกิลบริเวณ: ตัดสินบน server เท่านั้นใน `PlayerInventory.ServerUseSelected`/`ServerTick`; ผลต่อเพื่อนผ่าน `PlayerInventory.ServerDrainMana`/`ServerDrainStamina` (server) + `DungeonAgent.ServerTeleportTo` (server → ClientRpc ของ owner) หรือ fallback `transform.position` เมื่อไม่มี `DungeonAgent` (harness); ผลต่อมอนผ่าน `MonsterAgent.ServerApplyDamage`/`ServerApplySlow` (server)
  - Ending: client ส่งเจตนาผ่าน `DungeonManager.RequestClaimRoyalBlade()` → `[ServerRpc(RequireOwnership=false)] RequestClaimRoyalBladeServerRpc` (SenderClientId = ผู้ขอ); `DungeonManager.ServerClaimRoyalBlade(ulong)` และ `LobbyManager` จัดการ state แบบ server-only
- **ชนิด/ค่า/สูตร/ข้อความที่ pin:**
  - `ItemEffectKind` ต่อท้าย: `ManaSiphon = 4, GustBurst = 5, CompostParts = 6` (ค่าเดิม 0..3 ห้ามเปลี่ยน)
  - `ItemActionResult` ต่อท้าย: `UnknownRecipe = 19, MissingIngredients = 20` (ค่าเดิม 0..18 ห้ามเปลี่ยน)
  - `DungeonActionResult` ต่อท้าย: `EndingAlreadyClaimed = 29, AltarSealed = 30` (ค่าเดิม 0..28 ห้ามเปลี่ยน)
  - `DungeonPromptKind` เดิมไม่เปลี่ยน (ใช้ `FinaleAltar`)
  - `GameEnding : byte { None = 0, RoyalBlade = 1 }`; `LobbyPhase` ต่อท้าย `Ending = 3` (Lobby=0, Playing=1, GameOver=2 เดิม)
  - `CraftIngredientKind : byte { None = 0, MonsterPart = 1, Rice = 2 }`; `CraftOutputKind : byte { None = 0, Gear = 1, Fertilizer = 2, ManaPotion = 3 }`
  - `CraftRules`: `InteractRange = DungeonRules.InteractionRange` (= 4f), `WorkbenchPromptText = "Workbench: [E] Open crafting"`, `NoRecipesText = "Workbench: No recipes"`, `PanelTitleText = "WORKBENCH"`, `CloseLabel = "Close"`, `CraftButtonLabel = "Craft"`, `RiceLabel = "Rice"`; compost (ชิ้นส่วนต่อปุ๋ย 1 ถุง): `CompostCost(ManaSlimeGel)=2, (StormFeather)=3, (WaterCrabShell)=2, (WardenCrownShard)=1, อื่น ๆ 0`; `CompostBags(kind,count) = cost<=0 || count<cost ? 0 : count / cost`; `CompostBags(-2) = 0`
  - `ItemRules` (Plan 8): `StormRadius = 6f`, `StormPushDistance = 3f`, `StormPlayerStaminaDrain = 15f`, `StormMonsterDamage = 12f`; `SprayerRadius = 4f`, `SprayerPushDistance = 1.5f`, `SprayerPlayerStaminaDrain = 5f`, `SprayerSlowMultiplier = 0.5f`, `SprayerSoakSeconds = 4f`; `RingRootMultiplier = 0.25f`, `RingRootSeconds = 2f`, `RingFriendStaminaDrain = 8f`; `ManaSiphonDrain = 20f`, `ManaSiphonGainRatio = 0.5f`; `GustPushDistance = 2.5f`, `GustStaminaDrain = 10f`; `SkillRadiusEpsilon = 0.0001f`
  - `EndingRules`: `NoHolder = ulong.MaxValue`, `RoyalBladePromptText = "Take the royal blade: [E]"`, `EndingClaimedAltarText = "The royal altar rests. The royal blade has been claimed."`, `EndingTitleText = "ENDING - The Royal Blade is reclaimed"`, `EndingHostHintText = "Press Return to Lobby to continue."`, `EndingClientHintText = "The host will return everyone to the lobby."`, `FormatEndingBody(int holderPlayerNumber)` → `"Player {n} raises the Royal Blade. The usurper's curse breaks and the village is free!"` (n < 1 → 1, `CultureInfo.InvariantCulture`)
  - **สูตร/ไอเทมที่ pin (ดูตารางเต็มใน Task 1):** recipes เรียงตาม Id: `compost_bag`(0), `crown_compost`(1), `mana_tonic`(2), `slime_gel_charm`(3), `storm_feather_charm`(4), `water_crab_charm`(5); items เรียงตาม Id ใน `ItemDatabase` (หลังรวม 2 โฟลเดอร์): `mana_root_ring`(0), `slime_gel_charm`(1), `storm_feather_charm`(2), `storm_staff`(3), `water_crab_charm`(4), `water_sprayer`(5)
  - **ผลของสกิล (server-only, ระยะแนวนอน XZ `InSkillRadius(a,b,radius)` = `radius > 0 && HorizontalDistance(a,b) <= radius + SkillRadiusEpsilon`):**
    - `HarvestAll` (Storm Staff, ต้องผ่านเงื่อนไขเดิมทุกอย่าง: เลือกไว้ + มานาพอ + farm มี + farm เปิด + มีแปลง Grown ≥ 1 → `ServerApplyFarmArea` เดิม) **หลังหักมานาสำเร็จ** → `ApplyAreaSkill(HarvestAll)`: เพื่อนร่วมทีมทุกคน (`PlayerInventory` spawned อื่นที่ไม่ใช่ `this` และไม่ใช่ร่าง Body) ในรัศมี `StormRadius` รอบผู้ใช้ → ถูกผลักออกจากผู้ใช้ `StormPushDistance` (`ItemRules.PushPosition`) + `ServerDrainStamina(StormPlayerStaminaDrain)`; มอนมีชีวิต (`MonsterAgent.IsAlive`) ในรัศมี → `ServerApplyDamage(StormMonsterDamage, OwnerClientId)`
    - `WaterAll` (Water Sprayer, เงื่อนไขเดิม) → `ApplyAreaSkill(WaterAll)`: เพื่อนใน `SprayerRadius` → ผลัก `SprayerPushDistance` + `ServerDrainStamina(SprayerPlayerStaminaDrain)`; มอนมีชีวิตใน `SprayerRadius` → `ServerApplySlow(SprayerSlowMultiplier, SprayerSoakSeconds)` (ไม่ดาเมจ)
    - `WaterNearbyPulse` (Mana Root Ring, เงื่อนไข pulse เดิมทุกอย่าง: มานาพอ + farm เปิด + มีแปลง Seeded ใน `item.Radius` + `ServerApplyAction(Water)` Ok) **หลังหักมานาสำเร็จเท่านั้น** → `ApplyRingRoots(item)`: มอนมีชีวิตใน `item.Radius` → `ServerApplySlow(RingRootMultiplier, RingRootSeconds)`; เพื่อนใน `item.Radius` → `ServerDrainStamina(RingFriendStaminaDrain)` (ไม่ผลัก)
    - `ManaSiphon` (Slime Gel Charm, Active, `item.Radius`): เช็ค `CheckUseActive` เดิมก่อน; หาเพื่อน `PlayerInventory` spawned ที่ `!= this` ใน `item.Radius` รอบผู้ใช้ → `other.ServerDrainMana(ManaSiphonDrain)` นับเฉพาะรายที่ `drained > 0f` (`totalDrained += drained`, `targets++`); ถ้า `targets == 0` → `NothingToDo` (ไม่หักมานา); ไม่งั้น `_mana = min(MaxMana, max(0, _mana - item.ManaCost) + SiphonGain(totalDrained))` (`SiphonGain = max(0,total) * 0.5f`), คืน `Ok`; `item.Radius <= 0` → `NothingToDo`
    - `GustBurst` (Storm Feather Charm, Active, `item.Radius`): เช็ค `CheckUseActive`; `affected = PushOtherPlayers(item.Radius, GustPushDistance, GustStaminaDrain)`; ถ้า `affected == 0` → `NothingToDo` (ไม่หักมานา); ไม่งั้นหักมานา `item.ManaCost`, คืน `Ok`
    - `CompostParts` (Water Crab Charm, Active): คำนวณถุงต่อชนิดจาก `CompostBags(kind, CountOfPart(kind))` รวมทุก kind 1..4; ถ้ารวม `<= 0` → `NothingToDo` (ไม่หักมานา); ถ้า farm ไม่มี → `NoFarm`; ถ้า `!farm.IsFarmOpen` → `FarmClosed`; ไม่งั้น `farm.ServerAddFertilizer(totalBags)` (ล้มเหลว → `NoFarm`), `ServerRemoveMonsterPart(kind, bags * CompostCost(kind))` ทุกชนิดที่ bags > 0, หักมานา `item.ManaCost`, คืน `Ok` (เศษชิ้นส่วนที่แบ่งไม่ลงถุงเหลือในกระเป๋า)
    - `PushOtherPlayers(radius, pushDistance, staminaDrain)`: วน `FindObjectsByType<PlayerInventory>` spawned ทั้งหมด ข้าม `this`, ข้ามถ้า `DungeonManager` มีอยู่และสถานะของผู้เล่นนั้นเป็น `Body` (`TryGetPlayer(other.OwnerClientId, out entry)` + `entry.Status == Body`), ข้ามถ้าไม่อยู่ใน `InSkillRadius(transform.position, other.transform.position, radius)`; ถ้า `staminaDrain > 0` → `other.ServerDrainStamina(staminaDrain)`; ถ้า `pushDistance > 0` → `pushed = ItemRules.PushPosition(transform.position, transform.forward, other.transform.position, pushDistance)`; ถ้า other มี `DungeonAgent` spawned → `agent.ServerTeleportTo(pushed, other.transform.eulerAngles.y)` ไม่งั้น `other.transform.position = pushed; Physics.SyncTransforms();`; นับ `affected++` ต่อราย; คืนจำนวน
    - `ItemRules.PushPosition(casterPos, casterForward, targetPos, distance)`: `distance <= 0` → `targetPos`; `dir = XZ(targetPos - casterPos)`; ถ้า `|dir| < 0.0001` ใช้ `XZ(casterForward)`; ถ้ายัง `< 0.0001` ใช้ `Vector3.forward`; normalize; คืน `targetPos + dir * distance` (คง y ของ target)
    - `MonsterAgent`: `ServerApplySlow(float multiplier, float seconds)` (server-only, `!IsAlive`/`seconds<=0` → false; `m = clamp(multiplier, 0.05, 1)`; `m >= 1` → false; ถ้ายังไม่ slowed → `_slowMultiplier = m; _slowTimer = seconds`; ไม่งั้น `_slowMultiplier = min(_slowMultiplier, m); _slowTimer = max(_slowTimer, seconds)`; คืน true); `IsSlowed = _slowTimer > 0 && _slowMultiplier < 1`; `SlowMultiplier = _slowTimer > 0 ? _slowMultiplier : 1f`; `TickSlow(dt)` เรียกหลัง guard แรกของ `ServerTick` **ก่อน** ตรวจ dungeon/def (ให้เทสต์ monster เดี่ยว tick ได้): `if (_slowTimer <= 0) return; _slowTimer = max(0, _slowTimer - dt); if (_slowTimer <= 0) _slowMultiplier = 1f;`; ความเร็วใน `MoveTowards` คูณ `SlowMultiplier` ทุก state (Chase/Return/Patrol); reset ใน `ConfigureServer`
  - **การคราฟต์ (`CraftRules.CheckCraft(recipe, context, outputGear, alreadyOwnedGear, out outputWeight)`)** ลำดับ: `recipe == null` → `UnknownRecipe`; `context.GameOver` → `GameOver`; output ไม่ถูกต้อง (`OutputKind == None`, หรือ Gear และ (`outputGear == null` หรือ `OutputItemId` ว่าง/`OutputCount <= 0`)) → `InvalidItem`; Gear และ `alreadyOwnedGear` → `AlreadyOwned`; ingredient ใด `Count` ไม่พอ (`MonsterPart`: `PartCounts[(int)Part]` — null array = 0; `Rice`: `RiceStock`; `Kind == None` ข้าม/ไม่นับ) → `MissingIngredients`; `outputWeight`: Gear = `outputGear.Weight * OutputCount`, ManaPotion = `ItemRules.ManaPotionWeight * OutputCount`, Fertilizer = 0; ถ้า `OutputKind != Fertilizer` และ `context.Weight + outputWeight > context.Capacity + ItemRules.WeightEpsilon` → `Overweight`; ไม่งั้น `Ok`
  - **`PlayerInventory.ServerCraft(string recipeId)`:** `!IsSpawned || !IsServer` → `NotServer`; `recipe = RecipeDatabase.Find(recipeId)`; null → `UnknownRecipe`; `gameOver = economy != null && economy.IsGameOver`; `gameOver` → `GameOver`; `farm = EnsureFarm()`; ถ้า recipe ต้องการ `Rice` หรือ `OutputKind == Fertilizer` และ (`farm == null || !farm.IsSpawned`) → `NoFarm`; `outputGear = OutputKind == Gear ? ItemDatabase.Find(OutputItemId) : null`; `alreadyOwned = OutputKind == Gear && outputGear != null && HasItem(OutputItemId)`; `ctx = BuildCraftContext(farm, gameOver)`; `check = CraftRules.CheckCraft(...)`; ถ้า `!= Ok` → ยิง `Crafted?.Invoke(OwnerClientId, recipe.Id, check)` แล้วคืน `check` (ไม่ mutate อะไร); ถ้า Ok → หัก ingredients: MonsterPart → `ServerRemoveMonsterPart(part, count)`, Rice → `farm.ServerTakeRice(count)`; ให้ผล: Gear → `_items.Add(new CarriedItem(ItemDatabase.IndexOf(OutputItemId)))` + ถ้า `_selectedIndex < 0` ตั้งเป็น index สุดท้าย; ManaPotion → `_manaPotions.Value += OutputCount`; Fertilizer → `farm.ServerAddFertilizer(OutputCount)`; ยิง `Crafted?.Invoke(OwnerClientId, recipe.Id, Ok)`; คืน `Ok`
  - **Ending flow:** `DungeonRules.ResolveFinaleAltarPrompt(inDungeon, floor, bossDefeated, Ending)` (4-arg ใหม่; 3-arg เดิม **ไม่เปลี่ยน**): `!inDungeon || floor != 5` → None; `Ending != None` → `DungeonPrompt(true, FinaleAltar, NotActive, EndingClaimedAltarText)`; `!bossDefeated` → `DungeonPrompt(true, FinaleAltar, NotActive, FinaleAltarText)`; ไม่งั้น → `DungeonPrompt(true, FinaleAltar, Ok, "Take the royal blade: [E]")`; `DungeonInteractor` ใช้ 4-arg + `TryInteract` case `FinaleAltar` → `_manager.RequestClaimRoyalBlade()`
  - `DungeonManager.ServerClaimRoyalBlade(ulong clientId)` ลำดับ: `!IsSpawned || !IsServer` → `NotServer`; `!_isActive` → `NotActive`; `_ending != None` → `EndingAlreadyClaimed`; `!_bossDefeated` → `AltarSealed`; ไม่มี participant → `NoParticipant`; สถานะ != `InDungeon` → `NotInDungeon`; ชั้น != 5 → `NotOnFloor`; ไม่งั้น `_ending = RoyalBlade; _endingHolder = clientId; EndingReached?.Invoke(RoyalBlade, clientId); return Ok`
  - `LobbyManager.HandleDungeonEnding(ending, holderClientId)`: `!IsSpawned || !IsServer || ending == None || _phase != Playing` → return; `number = _dungeon != null && _dungeon.IsSpawned ? _dungeon.GetPlayerNumber(holderClientId) : 0`; `_ending = ending; _endingHolderNumber = max(0, number)`; ถ้า `_dungeon` spawned → `_dungeon.ServerEndRun()`; `TeleportAllToLobby()`; `_gameOverReason = None`; `SetPhase(Ending)`; `EnforcePause()`; `EndingShown?.Invoke(ending)` — **ไม่ auto-return** (อยู่จน host กด Return to Lobby); ไม่แตะ `EconomyManager.IsGameOver`
  - `LobbyManager.ServerReturnToLobby`: อนุญาตเมื่อ `_phase == GameOver || _phase == Ending`; เมื่อสำเร็จ: `TeleportAllToLobby(); _ending = None; _endingHolderNumber = 0; SetPhase(Lobby); _gameOverElapsed = 0; EnforcePause();` คืน true; `ServerStartRound` reset `_ending = None; _endingHolderNumber = 0` ด้วย
- **ผลกระทบต่อเทสต์เดิม (ตรวจแล้ว):**
  - **แก้ไข 1 method ใน 1 ไฟล์:** `Assets/Tests/PlayMode/CombatInteractorTests.cs` → `Interact_Altar_AfterBossDefeated_ShowsAwakenedPrompt_StillNotActionable` เขียนใหม่เป็น `Interact_Altar_AfterBossDefeated_ShowsRoyalBladePrompt_AndClaims` (ดู Task 3; จำนวน method เท่าเดิม ไม่นับเป็นของใหม่)
  - **ห้ามแก้เทสต์เดิมไฟล์อื่นทั้งหมด** — `DungeonRulesTests` (2-arg), `CombatRulesTests` (3-arg `ResolveFinaleAltarPrompt(true,5,true)` ยังคืน awakened text non-actionable เหมือนเดิม), `DungeonBodyReviveTests`, `MonsterDirectorTests`, `DungeonInteractorTests.Interact_FinaleAltar_ShowsSealedPrompt_NotActionable`, `LobbyRulesTests`, `LobbyHudTests`, `LobbyManagerHostTests`, `PlayerInventoryHostTests` (Storm/Sprayer/Ring ใน harness ไม่มีเพื่อน/มอน → ผลเดิมทุกตัวเลข), `ItemRulesTests`/`ItemCatalogTests` (`ItemDatabase.Count >= 3` และค้นด้วย id), `ItemInteractorTests`, `ItemSceneTests` (ไม่ตรวจจำนวน item/recipes), `DungeonSceneTests`/`CombatSceneTests`/`AudioSceneTests` (ฉากไม่ถูก rebuild → เหมือนเดิมทุกอย่าง)
  - `FarmManagerPrefabBuilder` ตั้ง `autoSupplySeeds=false, autoSupplyFertilizer=false` อยู่แล้ว; `FarmManager.ServerAddFertilizer`/`ServerTakeRice`/`RiceStock` มีอยู่แล้ว — **ไม่แก้ `FarmManager.cs`**
- **เครื่องมือ/เครื่อง:** RAM 16GB — ก่อน rebuild prefab/รันเทสต์ ให้ตรวจ `unity status` ว่า Editor ว่าง (โหมด Play หยุดอยู่, ฉากไม่ dirty/บันทึกแล้ว, ไม่มีเพื่อนร่วมทีมค้าง) ห้ามเปิด Unity instance ซ้อน 2 ตัว (ตอนนี้ผู้ใช้อาจเปิดโปรเจกต์ `Playground` อยู่ — ตรวจสถานะก่อน); ใช้ `unity status/open/command/capture`; รัน PlayMode tests ด้วย `unity test --mode PlayMode --filter <class> -o TestResults/<ชื่อ>.xml` (batchmode — ใช้ได้เมื่อไม่มี Editor อื่นเปิดโปรเจกต์เดียวกัน) หรือ Test Runner ใน Editor; เรียก builder ผ่านเมนูใน Editor (`ChromaDemo/Crafting/Rebuild Craft Catalog`, `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs`) หรือ `unity command`; **ห้ามสั่ง `unity close` กับ Editor ของเจ้าของ/เพื่อนร่วมทีม**
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-16-pre-plan8/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; runtime ใหม่: crafting อยู่ใน `Assets/Scripts/Crafting/`, ending อยู่ใน `Assets/Scripts/Ending/`
- UI ใช้ legacy uGUI (`Text`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; ตัวเลขทุกอันใช้ `CultureInfo.InvariantCulture`; ข้อความ UI/label เป็นภาษาอังกฤษ (ฟอนต์ไม่มี Thai — เหมือน Plan 6/6.5/7); ใช้ `Time.deltaTime`/`Time.time`
- ทุกชื่อคลาส/เมธอด/field/ค่า/ชื่อ GameObject/ข้อความ/ชื่อ prefab/ชื่อ asset/ชื่อ path/พอร์ต ที่ระบุในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed ไม่มี skipped ในกลุ่มใหม่** — passed ไม่น้อยกว่า (จำนวน passed ล่าสุดก่อน Plan 8 เช่น 459/459) + **33 test methods ใหม่** (Task 1: 11, Task 2: 9, Task 3: 8, Task 4: 5)

## Review Focus

1. **คราฟต์ผิดเงื่อนไขต้องไม่กินของ (atomic):** ไม่มีสูตร/เกมโอเวอร์/ของไม่พอ/น้ำหนักเกิน/มีไอเทม Gear นั้นอยู่แล้ว/ไม่มีฟาร์ม (สูตรที่ใช้ข้าวหรือได้ปุ๋ย) → ปฏิเสธด้วย `UnknownRecipe`/`GameOver`/`MissingIngredients`/`Overweight`/`AlreadyOwned`/`NoFarm` และ **ไม่หักชิ้นส่วน/ข้าว/มานา ไม่เพิ่มไอเทม/ยา/ปุ๋ย**; น้ำหนักพอดีความจุผ่าน, เกิน 0.01 ไม่ผ่าน → `CraftRulesTests.CheckCraft_ValidatesRecipeGameOverOwnershipIngredientsAndWeight`, `CraftingHostTests.Host_Craft_RejectsBadStates_WithoutConsumingInputs`, `Host_Craft_NoFarm_AndRequestRpc`, `Host_Craft_DeductsPartsRice_AndGrantsGearPotionFertilizer`
2. **สกิลบริเวณโดนเฉพาะในพื้นที่/ไม่โดนตัวเอง/ไม่หักมานาเมื่อไม่มีผล/ค่าไม่ติดลบ:** เพื่อนหรือมอนอยู่ที่ขอบรัศมีพอดีโดน, ไกลกว่า 0.01 ไม่โดน, ผู้ใช้ไม่โดนตัวเอง, เพื่อนที่อยู่ไกลไม่โดน; `NothingToDo`/`FarmClosed`/`NoMana` ไม่หักมานา; มานาไม่เกิน MaxMana, Stamina/Mana ไม่ติดลบ; Ring pulse ต้องรดน้ำจริงก่อนจึงหักมานาและจึง root/ฉุดเพื่อน; slow หมดอายุกลับเป็น 1 → `ItemSkillRulesTests.InSkillRadius_...`, `PushPosition_...`, `ItemSkillsHostTests` (6 methods), `PlayerInventoryHostTests` เดิม
3. **Altar/ending state machine:** ก่อนบอสตาย = sealed, หลังบอสตายชั้น 5 ขณะ InDungeon = actionable, กดได้ครั้งเดียวต่อ run (`EndingAlreadyClaimed`), ชั้นอื่น/ไม่อยู่ใน run = ปฏิเสธ; ending sync ผ่าน NetworkVariable ไป LobbyManager, รีเซ็ตเมื่อจบ run/กลับ lobby/เริ่มรอบใหม่; with Lobby → `LobbyPhase.Ending` ไม่ auto-return ไม่แตะ `EconomyManager.IsGameOver`; without Lobby → คงอยู่จน run จบ; wipe/tax game over ยังทำงานเดิม → `EndingRulesTests`, `EndingHostTests` (3), `EndingInteractorTests` (2), `EndingHudTests` (3), `CombatInteractorTests` (แก้ 1)
4. **UX โต๊ะคราฟต์:** prompt ขึ้นเฉพาะเมื่อเล็งโต๊ะในระยะ 4 ม. ขณะ cursor ล็อก/ไม่ถูกบล็อก; Esc ปลด cursor → prompt หาย กด E ไม่เปิด; เปิดแผงแล้วบล็อก input FPC + ปลด cursor, ปิดแล้วคืน; แถวที่กดไม่ได้กดแล้วไม่มีอะไรเกิดขึ้น; เกมโอเวอร์ → prompt "Shop closed - game over" ไม่ actionable; ไม่มีโต๊ะ/ไม่มีเซสชัน → ไม่ error → `CraftingStationTests` (5), `CraftRulesTests.FormatRecipeRow_...`
5. **ข้อมูล/ความเข้ากันได้ย้อนหลัง:** asset เดิมใน `Resources/Items` ไม่ถูกแก้; `ItemDatabase` รวม `Items` + `CraftedItems` เรียง Id ordinal (6 ชิ้นตามลำดับที่ pin); recipe/assets ใหม่โหลดผ่าน `RecipeDatabase`/`ItemDatabase`; `RecipeDatabase` ว่าง → prompt "Workbench: No recipes" ไม่ actionable; สกิลเดิมของ 3 ไอเทมเริ่มต้นยังทำงาน/ราคา/น้ำหนัก/มานาเดิมทุกค่า (เทสต์ Plan 5 เดิมผ่าน); slow ของ `MonsterAgent` ไม่ต่ำกว่า 0.05 และ reset ตอน configure → `CraftRulesTests.CraftCatalog_...`, `ItemSkillRulesTests.SiphonGain_...`, `CraftingStationTests.Prefabs_...`, `ItemSkillsHostTests`, `ItemCatalogTests`/`PlayerInventoryHostTests` เดิม

## Placement Checklist / Contract (โหมด A — ผู้ใช้วางเอง)

> ทีมไม่แตะฉาก/prefab ศิลป์ — prefab ของระบบสร้างโดย `Assets/Editor/Plan8PrefabBuilder.cs` (เมนู `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs`) และ **ผู้ใช้ลากวางเอง**

1. **`Assets/Resources/Crafting/CraftingTable.prefab` (โต๊ะทำงาน — ต้องมีในฉากบ้านถ้าต้องการกด E คราฟต์)**
   - วางใน `Assets/Scenes/Coop_Test.unity` (Prefabs/ฉากบ้าน) 1 ตัวที่พื้นห้อง โดยแนะนำตำแหน่ง **`(8.0, 0, 3.0)`** rotation **`(0, 90, 0)`** (ฝั่งผนังตะวันออกของห้อง ไม่ทับนา/ร้านค้า/แท่นขาย; ปรับได้ตามศิลป์) — ลากเป็น object เดี่ยว (ไม่ซ้อนใน prefab อื่น) ไม่ต้องลงทะเบียนใน `NetworkManager` (ไม่ใช่ NetworkObject)
   - **Contract ที่ระบบมองหา (ต้องคงถ้าจะ re-skin):** root ชื่อ `CraftingTable`; `BoxCollider` บน root (center `(0, 0.5, 0)`, size `(1.6, 1.0, 0.9)`, non-trigger, layer default); `CraftingTableView` (field `stationId = "workbench"`) + `CraftingStationController` (field `interactRange = 4`) บน root; ลูก `CraftingHud` (component `CraftingHud` — สร้าง Canvas เองตอน runtime) ; ลูก `Body` เป็น visual (ไม่มี collider, Cube primitive 1.6×1.0×0.9 ที่ local y 0.5, วัสดุ `Assets/Materials/Crafting/M_CraftingTable.mat`)
   - การใช้งาน: เดินเข้าไปมองโต๊ะในระยะ ≤ 4 ม. → prompt `"Workbench: [E] Open crafting"` → กด E เปิดแผงสูตร → คลิกปุ่ม **Craft** ของแถวที่ต้องการ (แถวที่ทำไม่ได้ปุ่มจะกดไม่ได้) → กด **Close** หรือ **Esc** เพื่อปิด
   - **ถ้าไม่มีในฉาก:** ไม่มี prompt/แผง และไม่มี error; `PlayerInventory.ServerCraft(...)` ยังทำงานได้ (system ไม่ผูกกับ object)
2. **`Assets/Resources/Ending/RoyalAltar.prefab` (แท่นดาบราชวงศ์ — สำรองไว้ใช้เมื่อห้องชั้น 5 เป็นงานศิลป์ใหม่)**
   - **ไม่ต้องวางใน `Coop_Test`**; ภายในดันเจี้ยนใช้ `Altar` ที่มีอยู่แล้วใน `Assets/Resources/Dungeon/Rooms/Room_Finale.prefab` (มี `DungeonFinaleAltarView` + `BoxCollider` ที่ local `(0, 0, 4.2)` อยู่แล้ว — ตรวจแล้ว ไม่ต้องแก้ prefab นั้น)
   - ถ้า Dr.animal/ผู้ใช้เปลี่ยน `Room_Finale.prefab` เป็นโมเดลใหม่ที่ไม่มีแท่น: ลาก `RoyalAltar.prefab` วางในห้องชั้น 5 ที่ local **`(0, 0, 4.2)`** (หรือตำแหน่ง anchor ของแท่นในห้อง) — **Contract:** root ชื่อ `RoyalAltar`; `BoxCollider` (center `(0, 0.8, 0)`, size `(2.4, 1.6, 1.2)`, non-trigger); component `DungeonFinaleAltarView` บน root; ลูก `Body` เป็น visual (Cube 2.4×1.6×1.2 ที่ local y 0.8, วัสดุ `Assets/Materials/Ending/M_RoyalAltar.mat`); ต้องเป็น collider ที่ raycast 4 ม. จากกล้องผู้เล่นชนถึงและอยู่ในห้อง `Room_Finale` (cell เดียวของชั้น 5)
   - **ถ้าไม่มีในห้อง:** prompt แท่นไม่ขึ้น (None) ไม่ error; ระบบอื่นของ run ปกติ
3. **ไม่มีการแก้/rebuild อย่างอื่นในฉากหรือ prefab เดิม** — ถ้าต้องการให้ฉากจริงมีโต๊ะ ให้ผู้ใช้ลาก `CraftingTable.prefab` เอง (ไม่รัน `CoopTestSceneBuilder`)

## File Structure (Plan 8)

**สร้างใหม่ — runtime (`Assets/Scripts/Crafting/`)**
- `CraftTypes.cs` — `CraftIngredientKind`, `CraftOutputKind`, `CraftIngredient` (struct, `OfPart`/`OfRice`), `CraftContext` (`PartKindCount = 5`, `PartCounts`, `RiceStock`, `Weight`, `Capacity`, `GameOver`), `CraftPrompt` (`None`, `HasTarget`, `Status`, `Text`, `IsActionable`)
- `RecipeDefinition.cs` — `ScriptableObject` (`[CreateAssetMenu(menuName = "ChromaDemo/Recipe Definition")]`): `Id, DisplayName, Description, OutputKind, OutputItemId, OutputCount, Ingredients`, `RequiredCount(CraftIngredientKind, MonsterPartKind)`, `HasIngredient(CraftIngredientKind, int minCount = 1)`, `Configure(string id, string displayName, string description, CraftOutputKind outputKind, string outputItemId, int outputCount, CraftIngredient[] ingredients)` (outputCount clamp ≥ 1; เก็บเฉพาะ ingredient ที่ `Kind != None && Count > 0`; ถ้า OutputKind != Gear ให้ `outputItemId = ""`)
- `RecipeDatabase.cs` — static catalog จาก `Resources/Crafting/Recipes` เรียง `Id` ordinal: `ResourcesFolder = "Crafting/Recipes"`, `All`, `Count`, `Find(string)`, `FindByIndex(int)`, `IndexOf(string)`, `Reload()` (รูปแบบเดียวกับ `ItemDatabase`)
- `CraftRules.cs` — static: constants ข้างบน, `CompostCost`, `CompostBags`, `ResolveWorkbenchPrompt(bool gameOver, int recipeCount) -> CraftPrompt`, `CheckCraft(RecipeDefinition, CraftContext, ItemDefinition outputGear, bool alreadyOwnedGear, out float outputWeight) -> ItemActionResult`, `FormatCost(RecipeDefinition) -> string`, `FormatOutput(RecipeDefinition, ItemDefinition outputGear) -> string`, `FormatRecipeRow(RecipeDefinition, CraftContext, ItemDefinition outputGear, bool alreadyOwnedGear) -> string`, `FormatInventoryLine(CraftContext) -> string`
- `CraftingTableView.cs` — marker `MonoBehaviour`: `[SerializeField] string stationId = "workbench"`, `StationId` (fallback "workbench"), `Configure(string)`
- `CraftingStationController.cs` — `[RequireComponent(typeof(CraftingTableView))] MonoBehaviour`: local-player UX (E เปิดแผง, Esc ปิด, raycast 4 ม., จัดการ prompt/block input FPC), `DefaultInteractRange = CraftRules.InteractRange`, `InteractRange`, `CurrentPrompt`, `IsPanelOpen`, `BoundHud`, `BoundInventory`, `EvaluatePrompt()`, `RefreshPrompt()`, `TryInteract()`, `OpenPanel()`, `ClosePanel()`
- `CraftingHud.cs` — `MonoBehaviour` uGUI สร้างด้วยโค้ด: `CraftingCanvas/{CraftingPromptPanel/PromptText, CraftingPanel/{TitleText, RecipeList/RecipeRow_i/{RowText, CraftButton/Label}, InventoryText, CloseButton/Label}}`; `IsOpen`, `IsPromptVisible`, `PromptText`, `RowCount`, `InventoryText`, events `RecipeClicked(int)`, `CloseRequested`, `ShowPrompt(string)`, `Open(PlayerInventory, FarmManager, EconomyManager)`, `RefreshView(PlayerInventory, FarmManager, EconomyManager)`, `Close()`, `GetRowText(int)`, `IsRowActionable(int)`, `ClickRow(int)`, `ClickClose()`

**สร้างใหม่ — runtime (`Assets/Scripts/Ending/`)**
- `EndingTypes.cs` — `enum GameEnding : byte { None = 0, RoyalBlade = 1 }`
- `EndingRules.cs` — `NoHolder`, `RoyalBladePromptText`, `EndingClaimedAltarText`, `EndingTitleText`, `EndingBodyFormat`, `EndingHostHintText`, `EndingClientHintText`, `FormatEndingBody(int holderPlayerNumber) -> string`

**สร้างใหม่ — runtime (partial class ของ `PlayerInventory`, `Assets/Scripts/Items/`)**
- `PlayerInventorySkills.cs` — partial: `event Action<ulong, ItemEffectKind, int> SkillAreaApplied`, `ServerDrainStamina(float) -> float`, `ServerUseManaSiphon/ServerUseGustBurst/ServerUseCompostParts(ItemDefinition) -> ItemActionResult`, `ApplyAreaSkill(ItemEffectKind)`, `ApplyRingRoots(ItemDefinition)`, `PushOtherPlayers(float radius, float pushDistance, float staminaDrain) -> int`, `ApplyMonsterArea(float radius, float damage, float slowMultiplier, float slowSeconds) -> int`
- `PlayerInventoryCrafting.cs` — partial: `event Action<ulong, string, ItemActionResult> Crafted`, `RequestCraft(string recipeId)`, `[ServerRpc] RequestCraftServerRpc(int recipeIndex)`, `ServerCraft(string recipeId) -> ItemActionResult`, `ServerCraftByIndex(int recipeIndex) -> ItemActionResult`, `ServerRemoveMonsterPart(MonsterPartKind kind, int count) -> bool`, `BuildCraftContext(FarmManager farm, bool gameOver) -> CraftContext` (public — client ใช้แสดงผลได้)

**แก้ไข — runtime (เพิ่มเติมเท่านั้น)**
- `Assets/Scripts/Items/ItemTypes.cs` — `ItemEffectKind` +4..6; `ItemActionResult` +19..20
- `Assets/Scripts/Items/ItemRules.cs` — Plan 8 constants + `InSkillRadius(Vector3, Vector3, float) -> bool`, `PushPosition(Vector3 casterPos, Vector3 casterForward, Vector3 targetPos, float distance) -> Vector3`, `SiphonGain(float totalDrained) -> float`
- `Assets/Scripts/Items/ItemDatabase.cs` — เพิ่ม `CraftedResourcesFolder = "CraftedItems"`; `EnsureLoaded` โหลด `ResourcesFolder` + `CraftedResourcesFolder` รวมกันแล้วคัดกรอง/เรียง `Id` ordinal/กันซ้ำแบบเดิม
- `Assets/Scripts/Items/PlayerInventory.cs` — `public sealed partial class PlayerInventory : NetworkBehaviour`; `ServerUseSelected` switch เพิ่ม 3 case (`ManaSiphon`/`GustBurst`/`CompostParts`); `ServerUseFarmArea` หลังหักมานาเพิ่ม `ApplyAreaSkill(item.Effect);`; `TryPulse` หลังหักมานาเพิ่ม `ApplyRingRoots(item);` (ไม่แก้ส่วนอื่น)
- `Assets/Scripts/Combat/MonsterAgent.cs` — `_slowTimer`, `_slowMultiplier`, `IsSlowed`, `SlowMultiplier`, `ServerApplySlow`, `TickSlow` (เรียกใน `ServerTick` หลัง guard แรก), คูณ `SlowMultiplier` ใน Chase/Return/Patrol speed, reset ใน `ConfigureServer`
- `Assets/Scripts/Dungeon/DungeonTypes.cs` — `DungeonActionResult` +29..30
- `Assets/Scripts/Dungeon/DungeonRules.cs` — `ResolveFinaleAltarPrompt(bool, int, bool, GameEnding)` overload (3-arg เดิมคงไว้)
- `Assets/Scripts/Dungeon/DungeonManager.cs` — `_ending` (`NetworkVariable<GameEnding>`), `_endingHolder` (`NetworkVariable<ulong>` default `EndingRules.NoHolder`), `Ending`, `HasEnding`, `EndingHolderClientId`, `event Action<GameEnding, ulong> EndingReached`, `ServerClaimRoyalBlade(ulong)`, `RequestClaimRoyalBlade()`, `[ServerRpc(RequireOwnership=false)] RequestClaimRoyalBladeServerRpc`, reset ใน `OnNetworkSpawn` (server)/`ServerStartRun`/`ServerEndRun`
- `Assets/Scripts/Dungeon/DungeonInteractor.cs` — altar ใช้ `ResolveFinaleAltarPrompt(inDungeon, floor, _manager.BossDefeated, _manager.Ending)`; `TryInteract` case `DungeonPromptKind.FinaleAltar` → `_manager.RequestClaimRoyalBlade(); return true;`
- `Assets/Scripts/Lobby/LobbyTypes.cs` — `LobbyPhase.Ending = 3`
- `Assets/Scripts/Lobby/LobbyManager.cs` — `_ending`, `_endingHolderNumber`, `Ending`, `EndingHolderNumber`, `event Action<GameEnding> EndingShown`, `BindDungeon` subscribe/unsubscribe `EndingReached`, `HandleDungeonEnding`, `ServerReturnToLobby` รับ `Ending`, reset ใน `ServerStartRound`/`ServerReturnToLobby`/`OnNetworkSpawn`(server)/`OnNetworkDespawn`
- `Assets/Scripts/Lobby/LobbyHud.cs` — consts `EndingPanelName = "EndingPanel"`, `EndingTitleTextName = "EndingTitleText"`, `EndingBodyTextName = "EndingBodyText"`, `EndingHintTextName = "EndingHintText"`; fields/panel + `ReturnToLobbyButton` ใต้ `EndingPanel`; props `IsEndingPanelVisible`, `EndingTitleText`, `EndingBodyText`, `EndingHintText`; `RefreshUi`/`UpdateCursor`/`BuildUi` เพิ่ม

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `CraftCatalogBuilder.cs` — `RecipesDir = "Assets/Resources/Crafting/Recipes"`, `CraftedItemsDir = "Assets/Resources/CraftedItems"`, const id ต่าง ๆ (ดู Task 1), `[MenuItem("ChromaDemo/Crafting/Rebuild Craft Catalog")] RebuildFromMenu()`, `public static void Build()` (upsert 6 recipes + 3 items, `EditorUtility.SetDirty`, `AssetDatabase.SaveAssets/Refresh`, `ItemDatabase.Reload()`, `RecipeDatabase.Reload()`, log `[CraftCatalogBuilder] Built ...`; **ไม่เรียก `ItemCatalogBuilder.Build()`**)
- `Plan8PrefabBuilder.cs` — `CraftingTablePrefabPath = "Assets/Resources/Crafting/CraftingTable.prefab"`, `RoyalAltarPrefabPath = "Assets/Resources/Ending/RoyalAltar.prefab"`, `CraftingTableRootName = "CraftingTable"`, `CraftingStationId = "workbench"`, `RoyalAltarRootName = "RoyalAltar"`, `CraftingTableMaterialPath = "Assets/Materials/Crafting/M_CraftingTable.mat"`, `RoyalAltarMaterialPath = "Assets/Materials/Ending/M_RoyalAltar.mat"`, `[MenuItem("ChromaDemo/Plan8/Rebuild Plan 8 Prefabs")] RebuildFromMenu()`, `BuildAll()`, `BuildCraftingTable()`, `BuildRoyalAltar()` — **สร้างเฉพาะ 2 prefab + 2 วัสดุนี้ ไม่แตะฉาก/prefab/asset อื่น**

**Generated by builders**
- `Assets/Resources/CraftedItems/{slime_gel_charm,storm_feather_charm,water_crab_charm}.asset`
- `Assets/Resources/Crafting/Recipes/{compost_bag,crown_compost,mana_tonic,slime_gel_charm,storm_feather_charm,water_crab_charm}.asset`
- `Assets/Materials/Crafting/M_CraftingTable.mat`, `Assets/Materials/Ending/M_RoyalAltar.mat`
- `Assets/Resources/Crafting/CraftingTable.prefab`, `Assets/Resources/Ending/RoyalAltar.prefab`

**Tests (`Assets/Tests/PlayMode/` — ไฟล์ใหม่ทั้งหมด ยกเว้นที่ระบุ)**
- Task 1: `CraftRulesTests.cs` (4 methods), `ItemSkillRulesTests.cs` (4), `EndingRulesTests.cs` (3)
- Task 2: `CraftingHostTests.cs` (3, พอร์ต 47950), `ItemSkillsHostTests.cs` (6, พอร์ต 47951)
- Task 3: `EndingHostTests.cs` (3, พอร์ต 47952), `EndingInteractorTests.cs` (2, พอร์ต 47953), `EndingHudTests.cs` (3, พอร์ต 47954); **แก้** `CombatInteractorTests.cs` (rewrite 1 method เดิม)
- Task 4: `CraftingStationTests.cs` (5, พอร์ต 47955)
- รวม **33 methods ใหม่** + แก้เดิม 1 method (จำนวนรวมเท่าเดิม)

---

### Task 1: กติกา/ชนิด/ข้อมูล — `CraftTypes` + `RecipeDefinition` + `RecipeDatabase` + `CraftRules` + ต่อยอด `ItemTypes`/`ItemRules`/`ItemDatabase`/`DungeonTypes`/`DungeonRules` + `EndingTypes`/`EndingRules` + `CraftCatalogBuilder` (C# ล้วน + SO assets)

**Files:**
- Create: `Assets/Scripts/Crafting/CraftTypes.cs`, `Assets/Scripts/Crafting/RecipeDefinition.cs`, `Assets/Scripts/Crafting/RecipeDatabase.cs`, `Assets/Scripts/Crafting/CraftRules.cs`, `Assets/Scripts/Ending/EndingTypes.cs`, `Assets/Scripts/Ending/EndingRules.cs`, `Assets/Editor/CraftCatalogBuilder.cs`
- Modify: `Assets/Scripts/Items/ItemTypes.cs`, `Assets/Scripts/Items/ItemRules.cs`, `Assets/Scripts/Items/ItemDatabase.cs`, `Assets/Scripts/Dungeon/DungeonTypes.cs`, `Assets/Scripts/Dungeon/DungeonRules.cs`
- Generated: `Assets/Resources/CraftedItems/*.asset` (3), `Assets/Resources/Crafting/Recipes/*.asset` (6)
- Test: `Assets/Tests/PlayMode/CraftRulesTests.cs`, `Assets/Tests/PlayMode/ItemSkillRulesTests.cs`, `Assets/Tests/PlayMode/EndingRulesTests.cs`

**Interfaces:**
- Consumes: `MonsterPartKind`, `MonsterRules.PartDisplayName`, `ItemDefinition`, `ItemDatabase`, `ItemRules.WeightEpsilon`, `ItemRules.ManaPotionWeight`, `DungeonPrompt`, `DungeonPromptKind`, `DungeonActionResult`, `DungeonRules.FinaleFloor`, `DungeonRules.FinalAltarText`, `DungeonRules.AltarAwakenedText`
- Produces (ทุกอย่างใน Global Constraints "ชนิด/ค่า/สูตร/ข้อความที่ pin"):
  - `CraftTypes.cs`: `CraftIngredientKind`, `CraftOutputKind`, `CraftIngredient` (`Kind/Part/Count`, `CraftIngredient(CraftIngredientKind, MonsterPartKind, int)`, `OfPart(MonsterPartKind, int)`, `OfRice(int)`), `CraftContext` (`PartKindCount = 5`, `PartCounts`, `RiceStock`, `Weight`, `Capacity`, `GameOver`), `CraftPrompt` (`None`, `HasTarget`, `Status`, `Text`, `IsActionable`, ctor `(bool hasTarget, ItemActionResult status, string text)`)
  - `RecipeDefinition`: properties + `RequiredCount(CraftIngredientKind kind, MonsterPartKind part) -> int` + `HasIngredient(CraftIngredientKind kind, int minCount = 1) -> bool` + `Configure(string id, string displayName, string description, CraftOutputKind outputKind, string outputItemId, int outputCount, CraftIngredient[] ingredients)`
  - `RecipeDatabase`: `ResourcesFolder`, `All`, `Count`, `Find(string)`, `FindByIndex(int)`, `IndexOf(string)`, `Reload()`
  - `CraftRules`: ตาม Global Constraints (ทุกเมธอดใน File Structure)
  - `ItemEffectKind.ManaSiphon = 4, GustBurst = 5, CompostParts = 6`; `ItemActionResult.UnknownRecipe = 19, MissingIngredients = 20`
  - `ItemRules`: constants Plan 8 + `InSkillRadius(Vector3 a, Vector3 b, float radius) -> bool`, `PushPosition(Vector3 casterPos, Vector3 casterForward, Vector3 targetPos, float distance) -> Vector3`, `SiphonGain(float totalDrained) -> float`
  - `ItemDatabase`: `CraftedResourcesFolder = "CraftedItems"`
  - `DungeonActionResult.EndingAlreadyClaimed = 29, AltarSealed = 30`; `DungeonRules.ResolveFinaleAltarPrompt(bool inDungeon, int floor, bool bossDefeated, GameEnding ending) -> DungeonPrompt`
  - `GameEnding`, `EndingRules` (ทุก member ข้างบน)
  - `ChromaDemo.EditorTools.CraftCatalogBuilder`: consts + `RebuildFromMenu()`, `Build()`
- **ตาราง recipe ที่ `CraftCatalogBuilder` สร้าง (`Assets/Resources/Crafting/Recipes/{id}.asset`):**

| ลำดับ (sorted Id) | Id | DisplayName | OutputKind | OutputItemId | OutputCount | Ingredients (เรียงตามลำดับนี้) | Description (ไม่ว่าง) |
|---|---|---|---|---|---|---|---|
| 0 | `compost_bag` | `Compost Bag` | Fertilizer | `""` | 2 | `WaterCrabShell` x1 + `ManaSlimeGel` x1 | `"Packs crab shell and slime gel into two bags of fertilizer."` |
| 1 | `crown_compost` | `Crown Compost` | Fertilizer | `""` | 3 | `WardenCrownShard` x1 | `"Grinds a warden crown shard into three bags of potent fertilizer."` |
| 2 | `mana_tonic` | `Mana Tonic` | ManaPotion | `""` | 1 | `ManaSlimeGel` x2 | `"Brews two mana slime gels into one mana potion."` |
| 3 | `slime_gel_charm` | `Slime Gel Charm` | Gear | `slime_gel_charm` | 1 | `ManaSlimeGel` x3 + `Rice` x2 | `"Shapes slime gel and rice into a charm that siphons mana like a Mana Slime."` |
| 4 | `storm_feather_charm` | `Storm Feather Charm` | Gear | `storm_feather_charm` | 1 | `StormFeather` x3 + `ManaSlimeGel` x1 | `"Binds storm feathers with gel into a charm that looses a gust like a Storm Bird."` |
| 5 | `water_crab_charm` | `Water Crab Charm` | Gear | `water_crab_charm` | 1 | `WaterCrabShell` x3 + `Rice` x2 | `"A crab-shell charm whose spray breaks monster parts into fertilizer."` |

- **ตาราง ItemDefinition ใหม่ (`Assets/Resources/CraftedItems/{id}.asset`, สร้างด้วย `ItemCatalogBuilder`-style upsert ใน `CraftCatalogBuilder`):**

| ฟิลด์ | `slime_gel_charm` | `storm_feather_charm` | `water_crab_charm` |
|---|---|---|---|
| DisplayName | `Slime Gel Charm` | `Storm Feather Charm` | `Water Crab Charm` |
| Rarity | `Common` | `Legendary` | `Legendary` |
| Type | `Active` | `Active` | `Active` |
| Effect | `ManaSiphon` | `GustBurst` | `CompostParts` |
| Weight | `0.5f` | `0.5f` | `1f` |
| ManaCost | `10f` | `15f` | `10f` |
| Radius | `4f` | `5f` | `0f` |
| Interval | `0f` | `0f` | `0f` |
| ManaRegenBonus | `0f` | `0f` | `0f` |
| Price | `0` | `0` | `0` |
| Description | `"Carved from Mana Slime gel. Siphons mana from nearby allies - part of the slime's mana bite."` | `"A charm of storm feathers. Releases a gust that shoves nearby allies - a shard of the Storm Bird's gust bolt."` | `"A water-crab shell charm. Its spray breaks carried monster parts down into fertilizer."` |
| Pros | `"Drains 20 mana from each nearby player and returns half to you."` | `"Knocks nearby players back 2.5 m and drains 10 stamina from them."` | `"Turns carried monster parts into fertilizer bags."` |
| Cons | `"Costs 10 mana; hits your friends; 0.5 kg."` | `"Costs 15 mana; hits your friends too; 0.5 kg."` | `"Costs 10 mana; only works while the farm is open; 1 kg."` |

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CraftRulesTests.cs`**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class CraftRulesTests
    {
        [Test]
        public void CraftCatalog_RecipesAndItems_MatchPinnedTables()
        {
            RecipeDatabase.Reload();
            ItemDatabase.Reload();
            Assert.AreEqual(6, RecipeDatabase.Count);
            string[] recipeIds = { "compost_bag", "crown_compost", "mana_tonic", "slime_gel_charm", "storm_feather_charm", "water_crab_charm" };
            for (int i = 0; i < recipeIds.Length; i++)
            {
                Assert.AreEqual(recipeIds[i], RecipeDatabase.FindByIndex(i).Id);
                Assert.AreEqual(i, RecipeDatabase.IndexOf(recipeIds[i]));
                Assert.IsFalse(string.IsNullOrEmpty(RecipeDatabase.FindByIndex(i).Description));
            }
            Assert.IsNull(RecipeDatabase.Find("missing_recipe"));
            Assert.IsNull(RecipeDatabase.Find(""));
            Assert.IsNull(RecipeDatabase.Find(null));
            Assert.IsNull(RecipeDatabase.FindByIndex(-1));
            Assert.IsNull(RecipeDatabase.FindByIndex(RecipeDatabase.Count));

            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            Assert.AreEqual("Mana Tonic", tonic.DisplayName);
            Assert.AreEqual(CraftOutputKind.ManaPotion, tonic.OutputKind);
            Assert.AreEqual("", tonic.OutputItemId);
            Assert.AreEqual(1, tonic.OutputCount);
            Assert.AreEqual(1, tonic.Ingredients.Count);
            Assert.AreEqual(CraftIngredientKind.MonsterPart, tonic.Ingredients[0].Kind);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, tonic.Ingredients[0].Part);
            Assert.AreEqual(2, tonic.Ingredients[0].Count);
            Assert.IsFalse(tonic.HasIngredient(CraftIngredientKind.Rice));

            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            Assert.AreEqual(CraftOutputKind.Fertilizer, compost.OutputKind);
            Assert.AreEqual(2, compost.OutputCount);
            Assert.AreEqual(2, compost.Ingredients.Count);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, compost.Ingredients[0].Part);
            Assert.AreEqual(1, compost.Ingredients[0].Count);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, compost.Ingredients[1].Part);
            Assert.AreEqual(1, compost.Ingredients[1].Count);

            RecipeDefinition crown = RecipeDatabase.Find("crown_compost");
            Assert.AreEqual(CraftOutputKind.Fertilizer, crown.OutputKind);
            Assert.AreEqual(3, crown.OutputCount);
            Assert.AreEqual(1, crown.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.WardenCrownShard));

            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            Assert.AreEqual(CraftOutputKind.Gear, slimeRecipe.OutputKind);
            Assert.AreEqual("slime_gel_charm", slimeRecipe.OutputItemId);
            Assert.AreEqual(1, slimeRecipe.OutputCount);
            Assert.AreEqual(2, slimeRecipe.Ingredients.Count);
            Assert.AreEqual(3, slimeRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(2, slimeRecipe.RequiredCount(CraftIngredientKind.Rice, MonsterPartKind.None));
            Assert.IsTrue(slimeRecipe.HasIngredient(CraftIngredientKind.Rice));
            Assert.AreEqual(CraftIngredientKind.Rice, slimeRecipe.Ingredients[1].Kind);

            RecipeDefinition stormRecipe = RecipeDatabase.Find("storm_feather_charm");
            Assert.AreEqual("storm_feather_charm", stormRecipe.OutputItemId);
            Assert.AreEqual(3, stormRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.StormFeather));
            Assert.AreEqual(1, stormRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.ManaSlimeGel));
            Assert.IsFalse(stormRecipe.HasIngredient(CraftIngredientKind.Rice));

            RecipeDefinition crabRecipe = RecipeDatabase.Find("water_crab_charm");
            Assert.AreEqual("water_crab_charm", crabRecipe.OutputItemId);
            Assert.AreEqual(3, crabRecipe.RequiredCount(CraftIngredientKind.MonsterPart, MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(2, crabRecipe.RequiredCount(CraftIngredientKind.Rice, MonsterPartKind.None));

            Assert.AreEqual(6, ItemDatabase.Count);
            string[] itemIds = { "mana_root_ring", "slime_gel_charm", "storm_feather_charm", "storm_staff", "water_crab_charm", "water_sprayer" };
            for (int i = 0; i < itemIds.Length; i++)
            {
                Assert.AreEqual(itemIds[i], ItemDatabase.FindByIndex(i).Id, "ItemDatabase index " + i);
                Assert.AreEqual(i, ItemDatabase.IndexOf(itemIds[i]));
            }

            ItemDefinition slime = ItemDatabase.Find("slime_gel_charm");
            Assert.AreEqual("Slime Gel Charm", slime.DisplayName);
            Assert.AreEqual(ItemRarity.Common, slime.Rarity);
            Assert.AreEqual(ItemType.Active, slime.Type);
            Assert.AreEqual(ItemEffectKind.ManaSiphon, slime.Effect);
            Assert.AreEqual(0.5f, slime.Weight, 0.0001f);
            Assert.AreEqual(10f, slime.ManaCost, 0.0001f);
            Assert.AreEqual(4f, slime.Radius, 0.0001f);
            Assert.AreEqual(0f, slime.Interval, 0.0001f);
            Assert.AreEqual(0f, slime.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(0, slime.Price);

            ItemDefinition feather = ItemDatabase.Find("storm_feather_charm");
            Assert.AreEqual("Storm Feather Charm", feather.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, feather.Rarity);
            Assert.AreEqual(ItemType.Active, feather.Type);
            Assert.AreEqual(ItemEffectKind.GustBurst, feather.Effect);
            Assert.AreEqual(0.5f, feather.Weight, 0.0001f);
            Assert.AreEqual(15f, feather.ManaCost, 0.0001f);
            Assert.AreEqual(5f, feather.Radius, 0.0001f);
            Assert.AreEqual(0, feather.Price);

            ItemDefinition crab = ItemDatabase.Find("water_crab_charm");
            Assert.AreEqual("Water Crab Charm", crab.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, crab.Rarity);
            Assert.AreEqual(ItemType.Active, crab.Type);
            Assert.AreEqual(ItemEffectKind.CompostParts, crab.Effect);
            Assert.AreEqual(1f, crab.Weight, 0.0001f);
            Assert.AreEqual(10f, crab.ManaCost, 0.0001f);
            Assert.AreEqual(0f, crab.Radius, 0.0001f);
            Assert.AreEqual(0, crab.Price);

            foreach (ItemDefinition crafted in new[] { slime, feather, crab })
            {
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Description));
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Pros));
                Assert.IsFalse(string.IsNullOrEmpty(crafted.Cons));
            }

            // Starter items remain untouched.
            Assert.AreEqual(ItemEffectKind.WaterAll, ItemDatabase.Find("water_sprayer").Effect);
            Assert.AreEqual(ItemEffectKind.HarvestAll, ItemDatabase.Find("storm_staff").Effect);
            Assert.AreEqual(ItemEffectKind.WaterNearbyPulse, ItemDatabase.Find("mana_root_ring").Effect);
        }

        private static CraftContext Ctx(int gel, int rice = 0, float weight = 0f, float capacity = 10f, bool gameOver = false)
        {
            return new CraftContext
            {
                PartCounts = new[] { 0, gel, 0, 0, 0 },
                RiceStock = rice,
                Weight = weight,
                Capacity = capacity,
                GameOver = gameOver,
            };
        }

        [Test]
        public void CheckCraft_ValidatesRecipeGameOverOwnershipIngredientsAndWeight()
        {
            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            ItemDefinition slimeCharm = ItemDatabase.Find("slime_gel_charm");
            Assert.AreEqual(ItemActionResult.UnknownRecipe, CraftRules.CheckCraft(null, Ctx(2), null, false, out _));
            Assert.AreEqual(ItemActionResult.GameOver, CraftRules.CheckCraft(tonic, Ctx(2, gameOver: true), null, false, out _));
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(tonic, Ctx(1), null, false, out _));
            Assert.AreEqual(ItemActionResult.Overweight, CraftRules.CheckCraft(tonic, Ctx(2, weight: 9.6f), null, false, out _), "9.6 + 0.5 > 10.0");
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(tonic, Ctx(2, weight: 9.5f), null, false, out float exactWeight), "9.5 + 0.5 == 10.0 fits.");
            Assert.AreEqual(0.5f, exactWeight, 0.0001f);
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(tonic, Ctx(2), null, false, out float potionWeight));
            Assert.AreEqual(0.5f, potionWeight, 0.0001f);
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(tonic, new CraftContext { PartCounts = null, Capacity = 10f }, null, false, out _));

            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            var charmCtx = new CraftContext { PartCounts = new[] { 0, 3, 0, 0, 0 }, RiceStock = 2, Weight = 0f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.AlreadyOwned, CraftRules.CheckCraft(slimeRecipe, charmCtx, slimeCharm, true, out _));
            Assert.AreEqual(ItemActionResult.InvalidItem, CraftRules.CheckCraft(slimeRecipe, charmCtx, null, false, out _));
            var noRiceCtx = new CraftContext { PartCounts = new[] { 0, 3, 0, 0, 0 }, RiceStock = 1, Weight = 0f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(slimeRecipe, noRiceCtx, slimeCharm, false, out _));
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(slimeRecipe, charmCtx, slimeCharm, false, out float charmWeight));
            Assert.AreEqual(0.5f, charmWeight, 0.0001f);

            // Fertilizer output carries no weight and is allowed even at full capacity.
            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            var compostCtx = new CraftContext { PartCounts = new[] { 0, 1, 0, 1, 0 }, RiceStock = 0, Weight = 10f, Capacity = 10f };
            Assert.AreEqual(ItemActionResult.Ok, CraftRules.CheckCraft(compost, compostCtx, null, false, out float bagWeight));
            Assert.AreEqual(0f, bagWeight, 0.0001f);
            compostCtx.PartCounts[3] = 0;
            Assert.AreEqual(ItemActionResult.MissingIngredients, CraftRules.CheckCraft(compost, compostCtx, null, false, out _));

            var temp = ScriptableObject.CreateInstance<RecipeDefinition>();
            temp.Configure("x", "X", "d", CraftOutputKind.Gear, "slime_gel_charm", 0, new[]
            {
                CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 0),
                CraftIngredient.OfPart(MonsterPartKind.ManaSlimeGel, 2),
                new CraftIngredient(CraftIngredientKind.None, MonsterPartKind.StormFeather, 5),
            });
            Assert.AreEqual(1, temp.OutputCount);
            Assert.AreEqual(1, temp.Ingredients.Count);
            Assert.AreEqual(2, temp.Ingredients[0].Count);
            Object.DestroyImmediate(temp);
        }

        [Test]
        public void CompostConversion_UsesPartCostsAndIntegerBags()
        {
            Assert.AreEqual(2, CraftRules.CompostCost(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(3, CraftRules.CompostCost(MonsterPartKind.StormFeather));
            Assert.AreEqual(2, CraftRules.CompostCost(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(1, CraftRules.CompostCost(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(0, CraftRules.CompostCost(MonsterPartKind.None));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 0));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 1));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.ManaSlimeGel, 5));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.StormFeather, 7));
            Assert.AreEqual(2, CraftRules.CompostBags(MonsterPartKind.StormFeather, 8));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.WaterCrabShell, 3));
            Assert.AreEqual(1, CraftRules.CompostBags(MonsterPartKind.WardenCrownShard, 1));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.None, 9));
            Assert.AreEqual(0, CraftRules.CompostBags(MonsterPartKind.StormFeather, -2));
        }

        [Test]
        public void FormatRecipeRow_WorkbenchPrompt_And_InventoryLine()
        {
            RecipeDefinition tonic = RecipeDatabase.Find("mana_tonic");
            RecipeDefinition slimeRecipe = RecipeDatabase.Find("slime_gel_charm");
            ItemDefinition slimeCharm = ItemDatabase.Find("slime_gel_charm");
            var okCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 1f, Capacity = 10f };
            Assert.AreEqual("Mana Slime Gel x2", CraftRules.FormatCost(tonic));
            Assert.AreEqual("Mana Potion x1", CraftRules.FormatOutput(tonic, null));
            Assert.AreEqual("Mana Tonic (Mana Slime Gel x2 -> Mana Potion x1)", CraftRules.FormatRecipeRow(tonic, okCtx, null, false));

            Assert.AreEqual("Mana Slime Gel x3 + Rice x2", CraftRules.FormatCost(slimeRecipe));
            Assert.AreEqual("Slime Gel Charm x1", CraftRules.FormatOutput(slimeRecipe, slimeCharm));
            var needCtx = new CraftContext { PartCounts = new[] { 0, 1, 0, 0, 0 }, RiceStock = 0, Weight = 0f, Capacity = 10f };
            Assert.AreEqual("Slime Gel Charm: Need Mana Slime Gel x3 + Rice x2", CraftRules.FormatRecipeRow(slimeRecipe, needCtx, slimeCharm, false));
            Assert.AreEqual("Slime Gel Charm: Already owned", CraftRules.FormatRecipeRow(slimeRecipe, okCtx, slimeCharm, true));

            var heavyCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 9.8f, Capacity = 10f };
            Assert.AreEqual("Mana Tonic: Too heavy (carry 10.3/10.0)", CraftRules.FormatRecipeRow(tonic, heavyCtx, null, false));

            var overCtx = new CraftContext { PartCounts = new[] { 0, 2, 0, 0, 0 }, RiceStock = 0, Weight = 0f, Capacity = 10f, GameOver = true };
            Assert.AreEqual("Shop closed - game over", CraftRules.FormatRecipeRow(tonic, overCtx, null, false));

            RecipeDefinition compost = RecipeDatabase.Find("compost_bag");
            Assert.AreEqual("Water Crab Shell x1 + Mana Slime Gel x1", CraftRules.FormatCost(compost));
            Assert.AreEqual("Fertilizer x2", CraftRules.FormatOutput(compost, null));

            Assert.AreEqual(
                "Parts: Gel 2  Feather 0  Shell 1  Shard 0  |  Rice 4  |  Weight 3.5/10.0",
                CraftRules.FormatInventoryLine(new CraftContext { PartCounts = new[] { 0, 2, 0, 1, 0 }, RiceStock = 4, Weight = 3.5f, Capacity = 10f }));

            CraftPrompt open = CraftRules.ResolveWorkbenchPrompt(false, 6);
            Assert.IsTrue(open.HasTarget);
            Assert.IsTrue(open.IsActionable);
            Assert.AreEqual(ItemActionResult.Ok, open.Status);
            Assert.AreEqual("Workbench: [E] Open crafting", open.Text);
            CraftPrompt closed = CraftRules.ResolveWorkbenchPrompt(true, 6);
            Assert.IsTrue(closed.HasTarget);
            Assert.IsFalse(closed.IsActionable);
            Assert.AreEqual(ItemActionResult.GameOver, closed.Status);
            Assert.AreEqual("Shop closed - game over", closed.Text);
            CraftPrompt empty = CraftRules.ResolveWorkbenchPrompt(false, 0);
            Assert.IsTrue(empty.HasTarget);
            Assert.IsFalse(empty.IsActionable);
            Assert.AreEqual(ItemActionResult.NothingToDo, empty.Status);
            Assert.AreEqual("Workbench: No recipes", empty.Text);
            Assert.IsFalse(CraftPrompt.None.HasTarget);
            Assert.IsFalse(CraftPrompt.None.IsActionable);
        }
    }
}
```

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `ItemSkillRulesTests.cs`**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemSkillRulesTests
    {
        [Test]
        public void SkillConstants_ArePinned()
        {
            Assert.AreEqual(6f, ItemRules.StormRadius);
            Assert.AreEqual(3f, ItemRules.StormPushDistance);
            Assert.AreEqual(15f, ItemRules.StormPlayerStaminaDrain);
            Assert.AreEqual(12f, ItemRules.StormMonsterDamage);
            Assert.AreEqual(4f, ItemRules.SprayerRadius);
            Assert.AreEqual(1.5f, ItemRules.SprayerPushDistance);
            Assert.AreEqual(5f, ItemRules.SprayerPlayerStaminaDrain);
            Assert.AreEqual(0.5f, ItemRules.SprayerSlowMultiplier);
            Assert.AreEqual(4f, ItemRules.SprayerSoakSeconds);
            Assert.AreEqual(0.25f, ItemRules.RingRootMultiplier);
            Assert.AreEqual(2f, ItemRules.RingRootSeconds);
            Assert.AreEqual(8f, ItemRules.RingFriendStaminaDrain);
            Assert.AreEqual(20f, ItemRules.ManaSiphonDrain);
            Assert.AreEqual(0.5f, ItemRules.ManaSiphonGainRatio);
            Assert.AreEqual(2.5f, ItemRules.GustPushDistance);
            Assert.AreEqual(10f, ItemRules.GustStaminaDrain);
            Assert.AreEqual(0.0001f, ItemRules.SkillRadiusEpsilon);
            // Plan 5 values unchanged.
            Assert.AreEqual(100f, ItemRules.MaxMana);
            Assert.AreEqual(100f, ItemRules.MaxStamina);
            Assert.AreEqual(40f, ItemRules.ManaPotionRestore);
            Assert.AreEqual(0.5f, ItemRules.ManaPotionWeight);
        }

        [Test]
        public void InSkillRadius_UsesHorizontalDistanceAndEpsilon()
        {
            Assert.IsTrue(ItemRules.InSkillRadius(Vector3.zero, new Vector3(6f, 3f, 0f), ItemRules.StormRadius), "Vertical offset is ignored.");
            Assert.IsTrue(ItemRules.InSkillRadius(Vector3.zero, new Vector3(0f, -2f, 4f), ItemRules.SprayerRadius), "Exact boundary is inside.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, new Vector3(0f, 0f, 4.001f), ItemRules.SprayerRadius));
            Assert.IsTrue(ItemRules.InSkillRadius(new Vector3(1f, 0f, 1f), new Vector3(4f, 0f, 5f), 5f), "3-4-5 boundary.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, Vector3.zero, 0f), "Zero radius hits nothing.");
            Assert.IsFalse(ItemRules.InSkillRadius(Vector3.zero, Vector3.zero, -1f));
        }

        [Test]
        public void PushPosition_PushesAwayFromCaster_WithFallbacks()
        {
            Vector3 pos = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(4f, 0.1f, 0f), 3f);
            Assert.AreEqual(7f, pos.x, 0.0001f);
            Assert.AreEqual(0.1f, pos.y, 0.0001f);
            Assert.AreEqual(0f, pos.z, 0.0001f);

            Vector3 diag = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(3f, 0f, 4f), 2.5f);
            Assert.AreEqual(4.5f, diag.x, 0.0001f);
            Assert.AreEqual(0f, diag.y, 0.0001f);
            Assert.AreEqual(6f, diag.z, 0.0001f);

            Vector3 stacked = ItemRules.PushPosition(Vector3.zero, Vector3.right, Vector3.zero, 2f);
            Assert.AreEqual(2f, stacked.x, 0.0001f);
            Assert.AreEqual(0f, stacked.z, 0.0001f);

            Vector3 fallback = ItemRules.PushPosition(Vector3.zero, Vector3.zero, Vector3.zero, 2f);
            Assert.AreEqual(0f, fallback.x, 0.0001f);
            Assert.AreEqual(2f, fallback.z, 0.0001f);

            Vector3 unchanged = ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(1f, 0f, 2f), 0f);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), unchanged);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), ItemRules.PushPosition(Vector3.zero, Vector3.forward, new Vector3(1f, 0f, 2f), -3f));
        }

        [Test]
        public void SiphonGain_And_NewEnumValues_AreAppended()
        {
            Assert.AreEqual((byte)3, (byte)ItemEffectKind.WaterNearbyPulse);
            Assert.AreEqual((byte)4, (byte)ItemEffectKind.ManaSiphon);
            Assert.AreEqual((byte)5, (byte)ItemEffectKind.GustBurst);
            Assert.AreEqual((byte)6, (byte)ItemEffectKind.CompostParts);
            Assert.AreEqual(18, (int)ItemActionResult.ManaFull);
            Assert.AreEqual(19, (int)ItemActionResult.UnknownRecipe);
            Assert.AreEqual(20, (int)ItemActionResult.MissingIngredients);
            Assert.AreEqual(12.5f, ItemRules.SiphonGain(25f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SiphonGain(0f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SiphonGain(-4f), 0.0001f);
        }
    }
}
```

- [ ] **Step 3: เขียนเทสต์ที่ยังไม่ผ่าน — `EndingRulesTests.cs`**

```csharp
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class EndingRulesTests
    {
        [Test]
        public void EndingTypes_And_DungeonResultValues_AreAppended()
        {
            Assert.AreEqual((byte)0, (byte)GameEnding.None);
            Assert.AreEqual((byte)1, (byte)GameEnding.RoyalBlade);
            Assert.AreEqual(28, (int)DungeonActionResult.PartTaken);
            Assert.AreEqual(29, (int)DungeonActionResult.EndingAlreadyClaimed);
            Assert.AreEqual(30, (int)DungeonActionResult.AltarSealed);
            Assert.AreEqual(ulong.MaxValue, EndingRules.NoHolder);
        }

        [Test]
        public void AltarPrompt_FourArg_IsActionableOnlyAfterBossAndBeforeClaim()
        {
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(false, 5, true, GameEnding.None).HasTarget);
            Assert.IsFalse(DungeonRules.ResolveFinaleAltarPrompt(true, 4, true, GameEnding.None).HasTarget);

            DungeonPrompt sealedPrompt = DungeonRules.ResolveFinaleAltarPrompt(true, 5, false, GameEnding.None);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.IsFalse(sealedPrompt.IsActionable);

            DungeonPrompt ready = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true, GameEnding.None);
            Assert.IsTrue(ready.HasTarget);
            Assert.IsTrue(ready.IsActionable);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, ready.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, ready.Status);
            Assert.AreEqual("Take the royal blade: [E]", ready.Text);

            DungeonPrompt claimed = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true, GameEnding.RoyalBlade);
            Assert.IsTrue(claimed.HasTarget);
            Assert.IsFalse(claimed.IsActionable);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, claimed.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, claimed.Status);
            Assert.AreEqual("The royal altar rests. The royal blade has been claimed.", claimed.Text);
            Assert.AreEqual(EndingRules.EndingClaimedAltarText, DungeonRules.ResolveFinaleAltarPrompt(true, 5, false, GameEnding.RoyalBlade).Text, "Claimed wins even without the boss flag.");

            // Legacy 3-arg overload stays as Plan 7 pinned it.
            DungeonPrompt legacy = DungeonRules.ResolveFinaleAltarPrompt(true, 5, true);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, legacy.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, legacy.Status);
            Assert.IsFalse(legacy.IsActionable);
            Assert.AreEqual(DungeonRules.AltarAwakenedText, legacy.Text);
        }

        [Test]
        public void EndingCopy_MatchesPinnedTexts()
        {
            Assert.AreEqual("ENDING - The Royal Blade is reclaimed", EndingRules.EndingTitleText);
            Assert.AreEqual("Take the royal blade: [E]", EndingRules.RoyalBladePromptText);
            Assert.AreEqual("The royal altar rests. The royal blade has been claimed.", EndingRules.EndingClaimedAltarText);
            Assert.AreEqual("Press Return to Lobby to continue.", EndingRules.EndingHostHintText);
            Assert.AreEqual("The host will return everyone to the lobby.", EndingRules.EndingClientHintText);
            Assert.AreEqual(
                "Player 1 raises the Royal Blade. The usurper's curse breaks and the village is free!",
                EndingRules.FormatEndingBody(1));
            Assert.AreEqual(
                "Player 3 raises the Royal Blade. The usurper's curse breaks and the village is free!",
                EndingRules.FormatEndingBody(3));
            Assert.AreEqual(EndingRules.FormatEndingBody(1), EndingRules.FormatEndingBody(0));
            Assert.AreEqual(EndingRules.FormatEndingBody(1), EndingRules.FormatEndingBody(-2));
        }
    }
}
```

- [ ] **Step 4: รันเทสต์ให้เห็นว่า FAIL (ยังไม่มีชนิด/เมธอด)**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftRulesTests|ChromaDemo.Tests.ItemSkillRulesTests|ChromaDemo.Tests.EndingRulesTests" -o TestResults/plan8-task1-red.xml` (หรือ Test Runner ใน Editor)
Expected: FAIL — compile error: `CraftContext`, `CraftRules`, `RecipeDatabase`, `RecipeDefinition`, `GameEnding`, `EndingRules`, `ItemEffectKind.ManaSiphon`, `ItemRules.StormRadius`, `DungeonRules.ResolveFinaleAltarPrompt(..., GameEnding)` ไม่มี

- [ ] **Step 5: สร้างไฟล์ runtime ตาม Interfaces (ชนิด/ข้อมูล/กติกา)**

สร้าง `CraftTypes.cs`, `RecipeDefinition.cs`, `RecipeDatabase.cs`, `CraftRules.cs`, `EndingTypes.cs`, `EndingRules.cs` ตาม File Structure + Global Constraints (ทุกค่าตาม pinned; `CraftRules`/`EndingRules` ใช้ `CultureInfo.InvariantCulture`; `RecipeDatabase` ลอจิกเหมือน `ItemDatabase` เปลี่ยน folder เป็น `CraftResourcesFolder = "Crafting/Recipes"` — ใช้ const ชื่อ `ResourcesFolder = "Crafting/Recipes"`); แก้ `ItemTypes.cs` (ต่อ enum), `ItemRules.cs` (เพิ่ม const + 3 เมธอดท้ายไฟล์), `ItemDatabase.cs` (โหลด 2 โฟลเดอร์: `[ResourcesFolder, CraftedResourcesFolder]` รวมก่อนคัดกรอง/เรียง/กันซ้ำ), `DungeonTypes.cs` (ต่อ `DungeonActionResult`), `DungeonRules.cs` (เพิ่ม overload 4-arg; 3-arg เดิมไม่แตะ)

- [ ] **Step 6: สร้าง `Assets/Editor/CraftCatalogBuilder.cs` ตาม Interfaces + ตาราง recipe/item แล้วรัน builder**

รันเมนู `ChromaDemo/Crafting/Rebuild Craft Catalog` (ใน Editor) หรือเรียก `ChromaDemo.EditorTools.CraftCatalogBuilder.Build()` ผ่าน `unity command`/Editor batch — **ห้ามเรียก `ItemCatalogBuilder.Build()` หรือ builder ฉาก/prefab อื่น**
Expected: assets 6 + 3 ถูกสร้างใน `Assets/Resources/Crafting/Recipes/` และ `Assets/Resources/CraftedItems/`; log `[CraftCatalogBuilder] Built Assets/Resources/Crafting/Recipes + Assets/Resources/CraftedItems`; `Assets/Resources/Items/*.asset` เดิมไม่ถูกแก้ (timestamp/เนื้อหาเดิม)

- [ ] **Step 7: รันเทสต์ให้ PASS**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftRulesTests|ChromaDemo.Tests.ItemSkillRulesTests|ChromaDemo.Tests.EndingRulesTests" -o TestResults/plan8-task1-green.xml`
Expected: PASS ทั้ง **11 methods** (4 + 4 + 3); `ItemCatalogTests`/`ItemRulesTests`/`DungeonRulesTests`/`CombatRulesTests` เดิมยัง PASS (รันเพิ่ม `--filter` กลุ่มนี้ถ้าต้องการ)

- [ ] **Step 8: (ข้าม commit — ไม่มี git) ตรวจไฟล์ที่แตะต้องตรง File Structure เท่านั้น**

---

### Task 2: กลไกฝั่ง server — partial `PlayerInventoryCrafting` + `PlayerInventorySkills` + `MonsterAgent.ServerApplySlow` + ต่อ `PlayerInventory.ServerUseSelected`/`ServerUseFarmArea`/`TryPulse`

**Files:**
- Create: `Assets/Scripts/Items/PlayerInventorySkills.cs`, `Assets/Scripts/Items/PlayerInventoryCrafting.cs`
- Modify: `Assets/Scripts/Items/PlayerInventory.cs` (เฉพาะที่ระบุ), `Assets/Scripts/Combat/MonsterAgent.cs`
- Test: `Assets/Tests/PlayMode/CraftingHostTests.cs` (พอร์ต 47950), `Assets/Tests/PlayMode/ItemSkillsHostTests.cs` (พอร์ต 47951)

**Interfaces:**
- Consumes (Task 1): `RecipeDefinition`, `RecipeDatabase`, `CraftRules` (`CheckCraft`, `CompostCost`, `CompostBags`), `CraftContext`, `ItemEffectKind.ManaSiphon/GustBurst/CompostParts`, `ItemActionResult.UnknownRecipe/MissingIngredients`, `ItemRules` (Plan 8 const + `InSkillRadius`, `PushPosition`, `SiphonGain`); ของเดิม: `PlayerInventory` (`_items`, `_parts`, `_mana`, `_manaPotions`, `_selectedIndex`, `ServerDrainMana`, `CountOfPart`, `HasItem`, `EnsureFarm`, `EnsureEconomy`, `OwnerClientId`), `FarmManager.ServerTakeRice/ServerAddFertilizer/RiceStock/IsFarmOpen`, `DungeonAgent.ServerTeleportTo`, `DungeonManager`, `MonsterAgent` (`IsAlive`, `IsSpawned`, `ServerApplyDamage(float, ulong)`, `transform`)
- Produces (ทุกตัวตาม Global Constraints):
  - `PlayerInventory.ServerDrainStamina(float amount) -> float`
  - `PlayerInventory.ServerUseManaSiphon/ServerUseGustBurst/ServerUseCompostParts(ItemDefinition item) -> ItemActionResult` (private — เรียกจาก `ServerUseSelected`)
  - `PlayerInventory.SkillAreaApplied` event `Action<ulong, ItemEffectKind, int>` (ยิงเมื่อมีผู้ถูกผลรวม > 0; arg = (ผู้ใช้, effect, จำนวนเพื่อน+มอนที่ถูกผล); สำหรับ `CompostParts` = จำนวนถุง)
  - `PlayerInventory.RequestCraft(string recipeId)`, `ServerCraft(string recipeId) -> ItemActionResult`, `ServerCraftByIndex(int recipeIndex) -> ItemActionResult`, `ServerRemoveMonsterPart(MonsterPartKind kind, int count) -> bool`, `BuildCraftContext(FarmManager farm, bool gameOver) -> CraftContext`, `Crafted` event `Action<ulong, string, ItemActionResult>` (ยิงทุกครั้งที่ recipe ถูก resolve แล้ว — รวมกรณีปฏิเสธ)
  - `MonsterAgent.IsSlowed -> bool`, `SlowMultiplier -> float`, `ServerApplySlow(float multiplier, float seconds) -> bool`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CraftingHostTests.cs`**

ใช้ harness แบบ `PlayerInventoryHostTests.StartHost` (NetworkManager + `Network/FarmManager` `ConfigureServer(FarmRules.DefaultPlotCount, false, false)` + `Network/EconomyManager` `ConfigureServer(startingMoney, ...)` + `Network/PlayerInventory` spawn เป็น host player ที่ `Vector3.zero`) พอร์ต **47950** — helper `AddRice(int plots)` (farm.ServerAddSeeds, ServerInteract 0 น้ำ/หว่าน, ServerStartNewDay, ServerInteract harvest) และ `SpawnInventory(...)` เหมือน Plan 5

```csharp
[UnityTest]
public IEnumerator Host_Craft_DeductsPartsRice_AndGrantsGearPotionFertilizer()
{
    StartHost(startingMoney: 100);
    yield return null;
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 10));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 2));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 2));
    AddRice(1); // 4 rice
    var results = new List<(string id, ItemActionResult result)>();
    _inventory.Crafted += (client, id, result) => results.Add((id, result));

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic")); // gel 10->8, potion 1
    Assert.AreEqual(1, _inventory.ManaPotions);
    Assert.AreEqual(8, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(4.5f, _inventory.Weight, 0.0001f); // 8*0.5 + 0.5

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("compost_bag")); // shell 2->1, gel 8->7, fertilizer 0->2
    Assert.AreEqual(2, _farm.FertilizerStock);
    Assert.AreEqual(7, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));
    Assert.AreEqual(4.8f, _inventory.Weight, 0.0001f);

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("crown_compost")); // shard 2->1, fertilizer 2->5
    Assert.AreEqual(5, _farm.FertilizerStock);
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WardenCrownShard));
    Assert.AreEqual(6.3f, _inventory.Weight, 0.0001f);

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // gel 7->4, rice 4->2, gear added+selected
    Assert.AreEqual(4, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(2, _farm.RiceStock);
    Assert.AreEqual(1, _inventory.ItemCount);
    Assert.AreEqual(0, _inventory.SelectedIndex);
    Assert.AreEqual("slime_gel_charm", _inventory.SelectedItem.Id);
    Assert.AreEqual(5.3f, _inventory.Weight, 0.0001f); // 4*0.5 + 0.8 + 1.5 + 0.5(potion) + 0.5(charm)

    Assert.AreEqual(4, results.Count);
    Assert.AreEqual(("mana_tonic", ItemActionResult.Ok), results[0]);
    Assert.AreEqual(("slime_gel_charm", ItemActionResult.Ok), results[3]);
    yield return null;
}

[UnityTest]
public IEnumerator Host_Craft_RejectsBadStates_WithoutConsumingInputs()
{
    StartHost(startingMoney: 100);
    yield return null;
    Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft("missing"));
    Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft(""));
    Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft(null));
    Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraftByIndex(-1));
    Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraftByIndex(99));
    Assert.AreEqual(ItemActionResult.MissingIngredients, _inventory.ServerCraft("mana_tonic")); // no gel yet
    Assert.AreEqual(0, _inventory.ManaPotions);

    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 6));
    AddRice(2); // 8 rice
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // gel 6->3, rice 8->6
    Assert.AreEqual(ItemActionResult.AlreadyOwned, _inventory.ServerCraft("slime_gel_charm"));
    Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(6, _farm.RiceStock);
    Assert.AreEqual(1, _inventory.ItemCount);

    // Overweight: charm 0.5 + gel 3*0.5=1.5 + shard 6*1.5=9.0 = 11.0; tonic needs +0.5 -> 11.5 > 10.0
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6));
    Assert.AreEqual(11.0f, _inventory.Weight, 0.0001f);
    Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerCraft("mana_tonic"));
    Assert.AreEqual(0, _inventory.ManaPotions);
    Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));

    // Exact fit: drop one shard -> 9.5 + 0.5 == 10.0 -> Ok
    Assert.IsTrue(_inventory.ServerRemoveMonsterPart(MonsterPartKind.WardenCrownShard, 1));
    Assert.AreEqual(9.5f, _inventory.Weight, 0.0001f);
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic"));
    Assert.AreEqual(1, _inventory.ManaPotions);
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.IsFalse(_inventory.ServerRemoveMonsterPart(MonsterPartKind.ManaSlimeGel, 2), "Cannot remove more than carried.");
    Assert.IsFalse(_inventory.ServerRemoveMonsterPart(MonsterPartKind.None, 1));

    // Game over blocks crafting without consuming.
    Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
    Assert.IsTrue(_economy.IsGameOver);
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 4)); // 5 gel
    int potionsBefore = _inventory.ManaPotions;
    Assert.AreEqual(ItemActionResult.GameOver, _inventory.ServerCraft("mana_tonic"));
    Assert.AreEqual(5, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(potionsBefore, _inventory.ManaPotions);
    yield return null;
}

[UnityTest]
public IEnumerator Host_Craft_NoFarm_And_RequestRpc_RoutesOwnerIntent()
{
    // Unspawned inventory rejects server craft calls.
    var loose = new GameObject("UnspawnedCraft");
    PlayerInventory unspawned = loose.AddComponent<PlayerInventory>();
    Assert.AreEqual(ItemActionResult.NotServer, unspawned.ServerCraft("mana_tonic"));
    Assert.AreEqual(ItemActionResult.NotServer, unspawned.ServerCraftByIndex(0));
    Assert.IsFalse(unspawned.ServerRemoveMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
    unspawned.RequestCraft("mana_tonic"); // no-op, must not throw
    Object.DestroyImmediate(loose);

    StartHost(startingMoney: 100, spawnFarm: false);
    yield return null;
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 5));
    // Recipe without rice/fertilizer works without a farm; RequestCraft (ServerRpc) routes to ServerCraft.
    _inventory.RequestCraft("mana_tonic");
    yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
    Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    // Rice / fertilizer recipes require a farm -> NoFarm, nothing consumed.
    Assert.AreEqual(ItemActionResult.NoFarm, _inventory.ServerCraft("slime_gel_charm"));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 1));
    Assert.AreEqual(ItemActionResult.NoFarm, _inventory.ServerCraft("compost_bag"));
    Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));
    yield return null;
}
```

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `ItemSkillsHostTests.cs`**

ใช้ harness แบบเดียวกัน (`ConfigureServer(FarmRules.DefaultPlotCount, false, false)`, economy 100, host inventory ที่ `Vector3.zero`) พอร์ต **47951** — `SpawnFriend(Vector3 pos, float mana, float stamina)` = instantiate `Network/PlayerInventory` + `ConfigureServer` + `Spawn(true)` (ไม่มี `DungeonAgent` → push ใช้ fallback `transform.position`), `SpawnMonster(MonsterKind kind, int id, int level, Vector3 pos)` = instantiate `MonsterRules.MonsterPrefabResourcePath(kind)` (ลงทะเบียน `AddNetworkPrefab` ทั้ง 4 ชนิดใน `StartHost`), `NetworkObject.Spawn(true)`, `agent.ConfigureServer(id, level, 1, pos, pos, null)`

```csharp
[UnityTest]
public IEnumerator Host_Storm_PushesAndDrainsFriends_AndDamagesMonstersInRadius()
{
    StartHost(startingMoney: 100);
    yield return null;
    ulong actor = _manager.LocalClientId;
    Assert.IsTrue(_farm.ServerAddSeeds(1));
    Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
    Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
    Assert.AreEqual(1, _farm.ServerStartNewDay()); // Grown
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));

    PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 50f, 100f);
    PlayerInventory far = SpawnFriend(new Vector3(9f, 0f, 0f), 50f, 100f);
    MonsterAgent nearMonster = SpawnMonster(MonsterKind.ManaSlime, 1, 2, new Vector3(5f, 0f, 0f));
    MonsterAgent farMonster = SpawnMonster(MonsterKind.ManaSlime, 2, 2, new Vector3(9f, 0f, 0f));
    int events = 0;
    _inventory.SkillAreaApplied += (id, effect, count) => { events++; Assert.AreEqual(actor, id); Assert.AreEqual(ItemEffectKind.HarvestAll, effect); Assert.AreEqual(2, count); };

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);
    Assert.AreEqual(4, _farm.RiceStock);
    // Near friend pushed 3 m away (+X) and drained 15 stamina; far friend untouched.
    Assert.AreEqual(7f, near.transform.position.x, 0.01f);
    Assert.AreEqual(85f, near.Stamina, 0.0001f);
    Assert.AreEqual(9f, far.transform.position.x, 0.01f);
    Assert.AreEqual(100f, far.Stamina, 0.0001f);
    // Near slime Lv2 (12 HP) dies to 12 damage; far slime untouched.
    Assert.IsFalse(nearMonster.IsAlive);
    Assert.IsTrue(farMonster.IsAlive);
    Assert.AreEqual(12f, Mathf.Ceil(farMonster.Hp), 0.0001f);
    Assert.AreEqual(1, events);
    // No ripe plot left -> NothingToDo costs no mana and does not touch anyone.
    Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
    Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(85f, near.Stamina, 0.0001f);
    yield return null;
}

[UnityTest]
public IEnumerator Host_Sprayer_PushesAndDrainsFriends_AndSoaksMonsters()
{
    StartHost(startingMoney: 100);
    yield return null;
    ulong actor = _manager.LocalClientId;
    Assert.IsTrue(_farm.ServerAddSeeds(2));
    Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
    Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor));
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg

    PlayerInventory near = SpawnFriend(new Vector3(3f, 0f, 0f), 50f, 100f);
    PlayerInventory far = SpawnFriend(new Vector3(5f, 0f, 0f), 50f, 100f);
    MonsterAgent nearMonster = SpawnMonster(MonsterKind.StormBird, 1, 6, new Vector3(3f, 0f, 1f));
    MonsterAgent farMonster = SpawnMonster(MonsterKind.StormBird, 2, 6, new Vector3(6f, 0f, 0f));

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
    Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
    Assert.AreEqual(4.5f, near.transform.position.x, 0.01f); // pushed 1.5 m away
    Assert.AreEqual(95f, near.Stamina, 0.0001f);
    Assert.AreEqual(5f, far.transform.position.x, 0.01f); // outside radius 4
    Assert.AreEqual(100f, far.Stamina, 0.0001f);
    Assert.IsTrue(nearMonster.IsAlive);
    Assert.IsTrue(nearMonster.IsSlowed);
    Assert.AreEqual(0.5f, nearMonster.SlowMultiplier, 0.0001f);
    Assert.IsFalse(farMonster.IsSlowed);
    Assert.AreEqual(1f, farMonster.SlowMultiplier, 0.0001f);
    nearMonster.ServerTick(3f);
    Assert.AreEqual(0.5f, nearMonster.SlowMultiplier, 0.0001f);
    nearMonster.ServerTick(1f);
    Assert.AreEqual(1f, nearMonster.SlowMultiplier, 0.0001f);
    Assert.IsFalse(nearMonster.IsSlowed);
    Assert.IsFalse(nearMonster.ServerApplySlow(0.05f, 0f));
    Assert.IsFalse(nearMonster.ServerApplySlow(1f, 2f));
    Assert.IsTrue(nearMonster.ServerApplySlow(0.01f, 2f));
    Assert.AreEqual(0.05f, nearMonster.SlowMultiplier, 0.0001f, "Slow multiplier is clamped to 0.05.");
    yield return null;
}

[UnityTest]
public IEnumerator Host_RingPulse_RootsMonsters_AndTugsFriends_OnlyWhenWatering()
{
    StartHost(startingMoney: 100);
    yield return null;
    ulong actor = _manager.LocalClientId;
    CreatePlotView(0, new Vector3(3f, 0f, 0f));
    Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow near plot 0
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55

    PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 50f, 100f);
    PlayerInventory far = SpawnFriend(new Vector3(6f, 0f, 0f), 50f, 100f);
    MonsterAgent nearMonster = SpawnMonster(MonsterKind.WaterCrab, 1, 8, new Vector3(2f, 0f, 0f));
    MonsterAgent farMonster = SpawnMonster(MonsterKind.WaterCrab, 2, 8, new Vector3(6f, 0f, 0f));

    _inventory.ServerTick(2f); // regen (2+0.5)*2 clamps 100, then pulse waters plot 0 (costs 8)
    Assert.AreEqual(92f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
    Assert.AreEqual(92f, near.Stamina, 0.0001f);
    Assert.AreEqual(100f, far.Stamina, 0.0001f);
    Assert.IsTrue(nearMonster.IsSlowed);
    Assert.AreEqual(0.25f, nearMonster.SlowMultiplier, 0.0001f);
    Assert.IsFalse(farMonster.IsSlowed);

    _inventory.ServerTick(2f); // no seeded plot in radius: no mana cost, no new root/tug
    Assert.AreEqual(97f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(92f, near.Stamina, 0.0001f);
    yield return null;
}

[UnityTest]
public IEnumerator Host_SlimeGelCharm_SiphonsManaFromFriends_AndFailsWithoutTargets()
{
    StartHost(startingMoney: 100);
    yield return null;
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 3));
    ulong actor = _manager.LocalClientId;
    AddRice(1); // rice 4
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // consumes 3 gel + 2 rice, selects charm
    Assert.AreEqual("slime_gel_charm", _inventory.SelectedItem.Id);
    Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(60f, _inventory.ServerDrainMana(60f), 0.0001f); // caster mana 40

    PlayerInventory friendA = SpawnFriend(new Vector3(3f, 0f, 0f), 100f, 100f);
    PlayerInventory friendB = SpawnFriend(new Vector3(2f, 0f, 1f), 5f, 100f);
    PlayerInventory friendFar = SpawnFriend(new Vector3(5f, 0f, 0f), 50f, 100f);

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(80f, friendA.Mana, 0.0001f);
    Assert.AreEqual(0f, friendB.Mana, 0.0001f);
    Assert.AreEqual(50f, friendFar.Mana, 0.0001f);
    // 40 - 10 cost + 50% of (20 + 5) drained = 42.5
    Assert.AreEqual(42.5f, _inventory.Mana, 0.0001f);

    friendA.transform.position = new Vector3(50f, 0f, 0f);
    friendB.transform.position = new Vector3(50f, 0f, 1f);
    Physics.SyncTransforms();
    Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
    Assert.AreEqual(42.5f, _inventory.Mana, 0.0001f, "No target costs no mana.");
    Assert.AreEqual(80f, friendA.Mana, 0.0001f);
    yield return null;
}

[UnityTest]
public IEnumerator Host_StormFeatherCharm_GustPushesAndDrainsFriends_WithoutDamage()
{
    StartHost(startingMoney: 100);
    yield return null;
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 3));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("storm_feather_charm"));
    Assert.AreEqual("storm_feather_charm", _inventory.SelectedItem.Id);

    PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 100f, 100f);
    PlayerInventory far = SpawnFriend(new Vector3(5.5f, 0f, 0f), 100f, 100f);
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(85f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(6.5f, near.transform.position.x, 0.01f); // pushed 2.5 m
    Assert.AreEqual(90f, near.Stamina, 0.0001f);
    Assert.AreEqual(5.5f, far.transform.position.x, 0.01f);
    Assert.AreEqual(100f, far.Stamina, 0.0001f);
    Assert.AreEqual(100f, near.Mana, 0.0001f, "Gust never touches mana or HP.");

    Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
    Assert.AreEqual(85f, _inventory.Mana, 0.0001f);
    yield return null;
}

[UnityTest]
public IEnumerator Host_WaterCrabCharm_ConvertsPartsToFertilizer_ThroughFarmHook()
{
    StartHost(startingMoney: 100);
    yield return null;
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 5));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 7));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 3));
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 1));
    AddRice(1); // rice 4
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("water_crab_charm")); // shell 3->0, rice 4->2
    Assert.AreEqual("water_crab_charm", _inventory.SelectedItem.Id);
    Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));

    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(5, _farm.FertilizerStock); // gel 5->2 bags (uses 4), feather 7->2 bags (uses 6), shard 1->1 bag
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.StormFeather));
    Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WardenCrownShard));
    Assert.AreEqual(90f, _inventory.Mana, 0.0001f);

    Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected()); // leftovers cannot form a bag
    Assert.AreEqual(90f, _inventory.Mana, 0.0001f);
    Assert.AreEqual(5, _farm.FertilizerStock);

    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2)); // 3 gel
    Assert.IsTrue(_farm.ServerSetSeized(true));
    Assert.AreEqual(ItemActionResult.FarmClosed, _inventory.ServerUseSelected());
    Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(5, _farm.FertilizerStock);
    Assert.AreEqual(90f, _inventory.Mana, 0.0001f);

    Assert.IsTrue(_farm.ServerSetSeized(false));
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
    Assert.AreEqual(6, _farm.FertilizerStock);
    Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
    yield return null;
}
```

- [ ] **Step 3: รันเทสต์ให้เห็นว่า FAIL**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftingHostTests|ChromaDemo.Tests.ItemSkillsHostTests" -o TestResults/plan8-task2-red.xml`
Expected: FAIL — `ServerCraft`, `RequestCraft`, `ServerRemoveMonsterPart`, `SkillAreaApplied`, `IsSlowed`, `SlowMultiplier`, `ServerApplySlow` ไม่มี

- [ ] **Step 4: สร้าง `PlayerInventoryCrafting.cs` + `PlayerInventorySkills.cs` และแก้ `PlayerInventory.cs`/`MonsterAgent.cs` ตาม Interfaces + Global Constraints**

- `PlayerInventory.cs`: เปลี่ยนเป็น `partial`; `ServerUseSelected` switch เพิ่ม 3 case; `ServerUseFarmArea` หลัง `_mana.Value = ...` เรียก `ApplyAreaSkill(item.Effect);`; `TryPulse` หลัง `_mana.Value = ...` เรียก `ApplyRingRoots(item);`
- `MonsterAgent.cs`: เพิ่ม `_slowTimer`/`_slowMultiplier`, `IsSlowed`, `SlowMultiplier`, `ServerApplySlow`, `TickSlow` (เรียกทันทีหลัง guard แรกของ `ServerTick`), คูณ `SlowMultiplier` ใน Chase (`def.MoveSpeed * SlowMultiplier`), Return (`def.MoveSpeed * SlowMultiplier`), Patrol (`def.MoveSpeed * MonsterRules.PatrolSpeedFactor * SlowMultiplier`), reset ใน `ConfigureServer` (`_slowTimer = 0f; _slowMultiplier = 1f;`)

- [ ] **Step 5: รันเทสต์ให้ PASS + ตรวจของเดิมไม่พัง**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftingHostTests|ChromaDemo.Tests.ItemSkillsHostTests|ChromaDemo.Tests.PlayerInventoryHostTests|ChromaDemo.Tests.PlayerInventoryCombatTests|ChromaDemo.Tests.PlayerInventoryResetTests|ChromaDemo.Tests.PlayerInventoryDungeonTests|ChromaDemo.Tests.MonsterDirectorTests" -o TestResults/plan8-task2-green.xml`
Expected: PASS ทั้งหมด — ใหม่ **9 methods** (3 + 6) + กลุ่มเดิม (PlayerInventory*, MonsterDirectorTests) ผ่านทุกตัว

- [ ] **Step 6: (ข้าม commit) ตรวจว่าไม่ได้แตะไฟล์นอก File Structure**

---

### Task 3: ตอนจบซ่อน/ดาบราชวงศ์ — `DungeonManager` claim + `DungeonInteractor` + `LobbyPhase.Ending` + `LobbyManager` ending state + `LobbyHud` EndingPanel + แก้เทสต์เดิม 1 method

**Files:**
- Modify: `Assets/Scripts/Dungeon/DungeonManager.cs`, `Assets/Scripts/Dungeon/DungeonInteractor.cs`, `Assets/Scripts/Lobby/LobbyTypes.cs`, `Assets/Scripts/Lobby/LobbyManager.cs`, `Assets/Scripts/Lobby/LobbyHud.cs`
- Modify (เทสต์เดิม 1 method): `Assets/Tests/PlayMode/CombatInteractorTests.cs`
- Test (ใหม่): `Assets/Tests/PlayMode/EndingHostTests.cs` (47952), `Assets/Tests/PlayMode/EndingInteractorTests.cs` (47953), `Assets/Tests/PlayMode/EndingHudTests.cs` (47954)

**Interfaces:**
- Consumes (Task 1): `GameEnding`, `EndingRules`, `DungeonActionResult.EndingAlreadyClaimed/AltarSealed`, `DungeonRules.ResolveFinaleAltarPrompt(..., GameEnding)`; ของเดิม: `DungeonManager` (`ServerStartRun`, `ServerDescend`, `ServerMarkBossDefeated`, `ServerEndRun`, `ServerAddTestParticipant`, `GetPlayerNumber`, `IsActive`, `_bossDefeated`, `Request*`/ServerRpc pattern), `DungeonInteractor`, `LobbyManager` (`BindDungeon`, `EnsureBindings`, `SetPhase`, `TeleportAllToLobby`, `EnforcePause`, `ServerStartRound`, `ServerReturnToLobby`, `_dungeon`, `_phase`, `_gameOverReason`, `_autoReturnSeconds`), `LobbyHud` (`RefreshUi`, `UpdateCursor`, `BuildUi`, `CreateButton`, `CreateText`, `SetCenter`, `RequestReturnToLobby`), `LobbyRules.*`
- Produces:
  - `DungeonManager`: `public GameEnding Ending { get; }`, `public bool HasEnding { get; }`, `public ulong EndingHolderClientId { get; }`, `public event Action<GameEnding, ulong> EndingReached`, `public DungeonActionResult ServerClaimRoyalBlade(ulong clientId)`, `public void RequestClaimRoyalBlade()`
  - `LobbyPhase.Ending = 3`
  - `LobbyManager`: `public GameEnding Ending { get; }`, `public int EndingHolderNumber { get; }`, `public event Action<GameEnding> EndingShown`
  - `LobbyHud`: consts `EndingPanelName = "EndingPanel"`, `EndingTitleTextName = "EndingTitleText"`, `EndingBodyTextName = "EndingBodyText"`, `EndingHintTextName = "EndingHintText"`; props `IsEndingPanelVisible`, `EndingTitleText`, `EndingBodyText`, `EndingHintText`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `EndingHostTests.cs`**

ใช้ harness เดียวกับ `DungeonWipeTests` (`StartHost` = NetworkManager + `Network/NetworkPlayer` + `Network/DayNightCycle` + `Network/EconomyManager` + `Network/DungeonManager`; `StartHostWithLobby(autoReturnSeconds)` เพิ่ม `Network/LobbyManager` `ConfigureServer` + wait `_lobby.BoundDungeon == _dungeon`; `EnterNight()` = `_cycle.ServerConfigureDayDuration(0.35f)` wait `CurrentPhase == Night && _dungeon.IsActive`) พอร์ต **47952**

```csharp
[UnityTest]
public IEnumerator Host_ClaimRoyalBlade_ValidatesPreconditionsAndClaimsOnce()
{
    yield return StartHost();
    var loose = new GameObject("UnspawnedDungeon");
    DungeonManager unspawned = loose.AddComponent<DungeonManager>();
    Assert.AreEqual(DungeonActionResult.NotServer, unspawned.ServerClaimRoyalBlade(0UL));
    Object.Destroy(loose);

    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    Assert.AreEqual(DungeonActionResult.AltarSealed, _dungeon.ServerClaimRoyalBlade(host), "Boss still alive.");
    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    Assert.AreEqual(DungeonActionResult.NotOnFloor, _dungeon.ServerClaimRoyalBlade(host), "Host is still on floor 1.");
    for (int i = 0; i < 4; i++)
    {
        Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    }
    Assert.AreEqual(DungeonActionResult.NoParticipant, _dungeon.ServerClaimRoyalBlade(999UL));
    int events = 0;
    GameEnding seenEnding = GameEnding.None;
    ulong seenHolder = EndingRules.NoHolder;
    _dungeon.EndingReached += (ending, holder) => { events++; seenEnding = ending; seenHolder = holder; };

    Assert.AreEqual(GameEnding.None, _dungeon.Ending);
    Assert.IsFalse(_dungeon.HasEnding);
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
    Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
    Assert.IsTrue(_dungeon.HasEnding);
    Assert.AreEqual(host, _dungeon.EndingHolderClientId);
    Assert.AreEqual(1, events);
    Assert.AreEqual(GameEnding.RoyalBlade, seenEnding);
    Assert.AreEqual(host, seenHolder);
    Assert.AreEqual(DungeonActionResult.EndingAlreadyClaimed, _dungeon.ServerClaimRoyalBlade(host));
    Assert.AreEqual(1, events);
    Assert.AreEqual(EndingRules.NoHolder, unspawned.EndingHolderClientId);
    Assert.AreEqual(GameEnding.None, unspawned.Ending);
    yield return null;
}

[UnityTest]
public IEnumerator Host_Ending_WithoutLobby_StaysUntilRunEnds_AndResetsOnNewRun()
{
    yield return StartHost();
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
    Assert.IsTrue(_dungeon.IsActive, "Without a LobbyManager the run keeps going.");
    Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);

    Assert.IsTrue(_dungeon.ServerEndRun());
    Assert.AreEqual(GameEnding.None, _dungeon.Ending);
    Assert.AreEqual(EndingRules.NoHolder, _dungeon.EndingHolderClientId);
    Assert.AreEqual(DungeonActionResult.NotActive, _dungeon.ServerClaimRoyalBlade(host));

    Assert.IsTrue(_dungeon.ServerStartRun(2, 999));
    Assert.AreEqual(GameEnding.None, _dungeon.Ending);
    Assert.AreEqual(DungeonActionResult.AltarSealed, _dungeon.ServerClaimRoyalBlade(host), "New run seals the altar again.");
    yield return null;
}

[UnityTest]
public IEnumerator Host_Ending_WithLobby_EntersEndingPhase_NoAutoReturn_ReturnAndStartReset()
{
    yield return StartHostWithLobby(autoReturnSeconds: 0.2f);
    Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
    Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    int shown = 0;
    GameEnding shownEnding = GameEnding.None;
    _lobby.EndingShown += e => { shown++; shownEnding = e; };

    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(host));
    Assert.AreEqual(LobbyPhase.Ending, _lobby.Phase);
    Assert.AreEqual(GameEnding.RoyalBlade, _lobby.Ending);
    Assert.AreEqual(1, _lobby.EndingHolderNumber);
    Assert.AreEqual(1, shown);
    Assert.AreEqual(GameEnding.RoyalBlade, shownEnding);
    Assert.AreEqual(GameOverReason.None, _lobby.GameOverReason);
    Assert.IsFalse(_economy.IsGameOver, "The ending is not a game over.");
    Assert.IsFalse(_dungeon.IsActive, "LobbyManager ends the run when the ending starts.");
    Assert.AreEqual(GameEnding.None, _dungeon.Ending, "Dungeon state is run-scoped and cleared.");
    Assert.IsTrue(_cycle.IsPaused);
    float deadline = Time.realtimeSinceStartup + 0.45f;
    while (Time.realtimeSinceStartup < deadline) yield return null;
    Assert.AreEqual(LobbyPhase.Ending, _lobby.Phase, "Ending never auto-returns to Lobby.");

    Assert.IsTrue(_lobby.ServerReturnToLobby());
    Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
    Assert.AreEqual(GameEnding.None, _lobby.Ending);
    Assert.AreEqual(0, _lobby.EndingHolderNumber);
    Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
    Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
    Assert.AreEqual(GameEnding.None, _lobby.Ending);
    Assert.AreEqual(0, _lobby.EndingHolderNumber);
    Assert.AreEqual(GameEnding.None, _dungeon.Ending);
    yield return null;
}
```

- [ ] **Step 2: เขียนเทสต์ที่ยังไม่ผ่าน — `EndingInteractorTests.cs`**

ใช้ harness แบบ `CombatInteractorTests` (`InputTestFixture`, `Keyboard`/`Mouse`, `StartHost` = NetworkManager + `Network/NetworkPlayer` + `Network/EconomyManager` + `Network/DungeonManager`; `StartRun()` = `_dungeon.ServerStartRun(1, 777)`; `ReplaceStation<DungeonFinaleAltarView>("TestAltar")` + `FaceStation()` = player ที่ `(0,0.05,3)` yaw 180 pitch 20) พอร์ต **47953**

```csharp
[UnityTest]
public IEnumerator Interact_Altar_ClaimedState_ShowsClaimedText_NotActionable()
{
    yield return StartHost();
    StartRun();
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
    ReplaceStation<DungeonFinaleAltarView>("TestAltar");
    FaceStation();
    yield return null;

    DungeonPrompt sealedPrompt = _interactor.RefreshPrompt();
    Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
    Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
    Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
    Assert.IsFalse(sealedPrompt.IsActionable);
    Assert.IsFalse(_interactor.TryInteract());

    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(_hostId));
    DungeonPrompt claimed = _interactor.RefreshPrompt();
    Assert.AreEqual(DungeonPromptKind.FinaleAltar, claimed.Kind);
    Assert.AreEqual(DungeonActionResult.NotActive, claimed.Status);
    Assert.AreEqual(EndingRules.EndingClaimedAltarText, claimed.Text);
    Assert.IsFalse(claimed.IsActionable);
    Assert.IsFalse(_interactor.TryInteract());
    Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
    yield return null;
}

[UnityTest]
public IEnumerator PressE_OnAwakenedAltar_ClaimsRoyalBlade_ThroughInput()
{
    yield return StartHost();
    StartRun();
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
    Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
    ReplaceStation<DungeonFinaleAltarView>("TestAltar");
    FaceStation();
    yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.Kind == DungeonPromptKind.FinaleAltar, 3f);
    Assert.AreEqual("Take the royal blade: [E]", _interactor.CurrentPrompt.Text);

    Press(_keyboard.eKey);
    yield return WaitUntil(() => _dungeon.Ending == GameEnding.RoyalBlade, 3f);
    Release(_keyboard.eKey);
    Assert.AreEqual(_hostId, _dungeon.EndingHolderClientId);
    yield return null;
}
```

- [ ] **Step 3: เขียนเทสต์ที่ยังไม่ผ่าน — `EndingHudTests.cs`**

ใช้ harness แบบ `LobbyHudTests` (`AudioSettingsStore.ResetAll()` ใน `[SetUp]`/teardown, `NetworkSession.StartHost(TestPort, true)`, `CreateHud()` = `new GameObject("LobbyHud").AddComponent<LobbyHud>()`, Canvas path `"LobbyCanvas/"`) **เพิ่ม `Network/DungeonManager`** spawn + wait `_lobbyMgr.BoundDungeon == _dungeonMgr && _lobbyMgr.BoundCycle == _cycleMgr && _lobbyMgr.BoundEconomy == _economyMgr && _economyMgr.BoundFarm == _farmMgr` (ต้อง spawn `Network/FarmManager` ด้วย) พอร์ต **47954**

```csharp
[Test]
public void LobbyRules_EndingCopy_And_PhaseEnumValues()
{
    Assert.AreEqual((byte)0, (byte)LobbyPhase.Lobby);
    Assert.AreEqual((byte)1, (byte)LobbyPhase.Playing);
    Assert.AreEqual((byte)2, (byte)LobbyPhase.GameOver);
    Assert.AreEqual((byte)3, (byte)LobbyPhase.Ending);
    Assert.AreEqual("ENDING - The Royal Blade is reclaimed", EndingRules.EndingTitleText);
    Assert.AreEqual("Press Return to Lobby to continue.", EndingRules.EndingHostHintText);
    Assert.AreEqual("The host will return everyone to the lobby.", EndingRules.EndingClientHintText);
    Assert.AreEqual(
        "Player 2 raises the Royal Blade. The usurper's curse breaks and the village is free!",
        EndingRules.FormatEndingBody(2));
}

[UnityTest]
public IEnumerator Hud_EndingPanel_ShowsTitleBodyAndHostButton_OnlyInEndingPhase()
{
    yield return StartHostWithLobby();
    CreateHud();
    yield return null;
    Assert.IsFalse(_hud.IsEndingPanelVisible);
    Assert.IsTrue(_hud.IsLobbyPanelVisible);
    Assert.IsNotNull(_hud.transform.Find("LobbyCanvas/EndingPanel/ReturnToLobbyButton").GetComponent<Button>());
    Assert.IsNotNull(_hud.transform.Find("LobbyCanvas/EndingPanel/EndingTitleText").GetComponent<Text>());

    Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
    yield return EnterNight(); // cycle short day -> Night + dungeon active (host player at floor 1)
    ulong host = _manager.LocalClientId;
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerDescend(host));
    Assert.IsTrue(_dungeonMgr.ServerMarkBossDefeated());
    Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerClaimRoyalBlade(host));
    yield return null;
    yield return null;

    Assert.AreEqual(LobbyPhase.Ending, _lobbyMgr.Phase);
    Assert.IsTrue(_hud.IsEndingPanelVisible);
    Assert.IsFalse(_hud.IsGameOverPanelVisible);
    Assert.IsFalse(_hud.IsLobbyPanelVisible);
    Assert.AreEqual(EndingRules.EndingTitleText, _hud.EndingTitleText);
    Assert.AreEqual(EndingRules.FormatEndingBody(1), _hud.EndingBodyText);
    Assert.AreEqual(EndingRules.EndingHostHintText, _hud.EndingHintText);
    Assert.IsTrue(_hud.transform.Find("LobbyCanvas/EndingPanel/ReturnToLobbyButton").gameObject.activeSelf);
}

[UnityTest]
public IEnumerator Hud_EndingReturnButton_ReturnsToLobby_AndClearsEnding()
{
    yield return StartHostWithLobby();
    CreateHud();
    yield return null;
    Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
    yield return EnterNight();
    ulong host = _manager.LocalClientId;
    for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerDescend(host));
    Assert.IsTrue(_dungeonMgr.ServerMarkBossDefeated());
    Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerClaimRoyalBlade(host));
    yield return null;
    yield return null;
    Assert.IsTrue(_hud.IsEndingPanelVisible);

    _hud.transform.Find("LobbyCanvas/EndingPanel/ReturnToLobbyButton").GetComponent<Button>().onClick.Invoke();
    yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Lobby, 3f);
    Assert.IsFalse(_hud.IsEndingPanelVisible);
    Assert.AreEqual(GameEnding.None, _lobbyMgr.Ending);
    Assert.AreEqual(0, _lobbyMgr.EndingHolderNumber);

    Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
    yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Playing, 3f);
    Assert.AreEqual(GameEnding.None, _lobbyMgr.Ending);
    Assert.IsFalse(_hud.IsEndingPanelVisible);

    // A normal wipe game over still shows GameOverPanel (not the ending panel).
    Assert.AreEqual(EconomyActionResult.Ok, _economyMgr.ServerTriggerWipe());
    yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.GameOver, 3f);
    Assert.IsTrue(_hud.IsGameOverPanelVisible);
    Assert.IsFalse(_hud.IsEndingPanelVisible);
    Assert.AreEqual(GameOverReason.Wipe, _lobbyMgr.GameOverReason);
}
```

- [ ] **Step 4: เขียนเทสต์เดิมใหม่ 1 method — `CombatInteractorTests.cs`**

เปลี่ยนชื่อ + เนื้อหา `Interact_Altar_AfterBossDefeated_ShowsAwakenedPrompt_StillNotActionable` → `Interact_Altar_AfterBossDefeated_ShowsRoyalBladePrompt_AndClaims` (ส่วน sealed prompt ก่อนบอสตายคงเดิมทุก assertion; หลัง `ServerMarkBossDefeated()`:)
```csharp
DungeonPrompt awake = _interactor.RefreshPrompt();
Assert.AreEqual(DungeonPromptKind.FinaleAltar, awake.Kind);
Assert.AreEqual(DungeonActionResult.Ok, awake.Status);
Assert.AreEqual("Take the royal blade: [E]", awake.Text);
Assert.IsTrue(awake.IsActionable);
Assert.IsTrue(_interactor.TryInteract());
Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
Assert.AreEqual(_hostId, _dungeon.EndingHolderClientId);
Assert.AreEqual(DungeonActionResult.EndingAlreadyClaimed, _dungeon.ServerClaimRoyalBlade(_hostId));
Assert.AreEqual(5, _dungeon.LocalFloor);
Assert.IsTrue(_dungeon.IsActive);
```

- [ ] **Step 5: รันเทสต์ให้เห็นว่า FAIL**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.EndingHostTests|ChromaDemo.Tests.EndingInteractorTests|ChromaDemo.Tests.EndingHudTests|ChromaDemo.Tests.CombatInteractorTests" -o TestResults/plan8-task3-red.xml`
Expected: FAIL — `Ending`, `ServerClaimRoyalBlade`, `RequestClaimRoyalBlade`, `EndingReached`, `LobbyPhase.Ending`, `EndingShown`, `EndingHolderNumber`, `IsEndingPanelVisible` ฯลฯ ไม่มี

- [ ] **Step 6: แก้ runtime ตาม Interfaces + Global Constraints**

- `DungeonManager.cs`: เพิ่ม NetworkVariables `_ending` (`new NetworkVariable<GameEnding>(GameEnding.None, Everyone, Server)`), `_endingHolder` (`new NetworkVariable<ulong>(EndingRules.NoHolder, Everyone, Server)`); props/event; `ServerClaimRoyalBlade` (ลำดับ validation ตาม pinned); `RequestClaimRoyalBlade()` แบบเดียวกับ `RequestReviveCarried` (`IsSpawned && NetworkManager != null && NetworkManager.IsListening` → `RequestClaimRoyalBladeServerRpc()`); reset `_ending`/`_endingHolder` ใน `OnNetworkSpawn` (server), `ServerStartRun`, `ServerEndRun`
- `DungeonInteractor.cs`: ใช้ overload 4-arg ตอนประเมิน `DungeonFinaleAltarView`; `TryInteract` switch เพิ่ม `case DungeonPromptKind.FinaleAltar: _manager.RequestClaimRoyalBlade(); return true;` (ไม่กระทบ `if (!prompt.IsActionable)` ด้านบน — `FinaleAltar` actionable แล้วจะเข้า switch)
- `LobbyTypes.cs`: `Ending = 3`
- `LobbyManager.cs`: NetworkVariables `_ending`, `_endingHolderNumber`; props/event; `OnNetworkSpawn` server reset; `BindDungeon(DungeonManager dungeon)` แบบ subscribe/unsubscribe (`if (_dungeon == dungeon) return; if (_dungeon != null && IsServer) _dungeon.EndingReached -= HandleDungeonEnding; _dungeon = dungeon; if (_dungeon != null && IsServer) _dungeon.EndingReached += HandleDungeonEnding;`); `OnNetworkDespawn` เรียก `BindDungeon(null);` แทน `_dungeon = null;`; `HandleDungeonEnding` ตาม pinned; `ServerReturnToLobby` อนุญาต `GameOver || Ending` + reset ending; `ServerStartRound` reset ending
- `LobbyHud.cs`: เพิ่ม `_endingPanel`/`_endingTitleText`/`_endingBodyText`/`_endingHintText`/`_endingReturnButton`; `BuildUi` สร้าง `EndingPanel` (centre 760×260, Image `(0.08f, 0.22f, 0.12f, 0.90f)`, `EndingTitleText` 24 Bold, `EndingBodyText` 17, `EndingHintText` 16, `ReturnToLobbyButton` ปุ่มเรียก `RequestReturnToLobby` — สร้างด้วย `CreateButton` เดิม) + `SetPanelActive(_endingPanel, false)`; `RefreshUi` เพิ่ม `inEnding` ตาม pinned; `UpdateCursor` เพิ่ม `IsEndingPanelVisible` ใน `overlayNeedsCursor`

- [ ] **Step 7: รันเทสต์ให้ PASS + ตรวจ Lobby เดิม**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.EndingHostTests|ChromaDemo.Tests.EndingInteractorTests|ChromaDemo.Tests.EndingHudTests|ChromaDemo.Tests.CombatInteractorTests|ChromaDemo.Tests.LobbyRulesTests|ChromaDemo.Tests.LobbyHudTests|ChromaDemo.Tests.LobbyManagerHostTests|ChromaDemo.Tests.LobbySceneTests|ChromaDemo.Tests.DungeonWipeTests|ChromaDemo.Tests.DungeonBodyReviveTests|ChromaDemo.Tests.DungeonInteractorTests" -o TestResults/plan8-task3-green.xml`
Expected: PASS ทั้งหมด — ใหม่ **8 methods** (3 + 2 + 3) + `CombatInteractorTests` (method ที่แก้ผ่าน) + Lobby/Dungeon เดิมผ่านทุกตัว

- [ ] **Step 8: (ข้าม commit)**

---

### Task 4: โต๊ะทำงาน (presentation/HUD/prefab) — `CraftingTableView` + `CraftingStationController` + `CraftingHud` + `Plan8PrefabBuilder` (สร้าง 2 prefab + 2 วัสดุ)

**Files:**
- Create: `Assets/Scripts/Crafting/CraftingTableView.cs`, `Assets/Scripts/Crafting/CraftingStationController.cs`, `Assets/Scripts/Crafting/CraftingHud.cs`, `Assets/Editor/Plan8PrefabBuilder.cs`
- Generated: `Assets/Resources/Crafting/CraftingTable.prefab`, `Assets/Resources/Ending/RoyalAltar.prefab`, `Assets/Materials/Crafting/M_CraftingTable.mat`, `Assets/Materials/Ending/M_RoyalAltar.mat`
- Test: `Assets/Tests/PlayMode/CraftingStationTests.cs` (พอร์ต 47955)

**Interfaces:**
- Consumes (Task 1/2): `RecipeDatabase`, `RecipeDefinition`, `CraftRules` (`ResolveWorkbenchPrompt`, `FormatRecipeRow`, `FormatInventoryLine`, `InteractRange`, consts), `CraftPrompt`, `CraftContext`, `PlayerInventory` (`RequestCraft`, `BuildCraftContext`, `HasItem`, `IsSpawned`), `FarmManager`, `EconomyManager`, `FirstPersonController` (`IsCursorLocked`, `IsInputBlocked`, `SetInputBlocked`, `UnlockCursor`, `LockCursor`), `DungeonFinaleAltarView`, `DungeonRules.InteractionRange`; Unity: `InputSystem` (`InputAction`, `Keyboard`? ใช้ `InputAction` เท่านั้น), `UnityEngine.UI` (`Canvas`, `CanvasScaler`, `GraphicRaycaster`, `Image`, `Text`, `Button`), `UnityEngine.EventSystems` (`EventSystem`), `UnityEngine.InputSystem.UI` (`InputSystemUIInputModule`)
- Produces: `CraftingTableView` (`StationId`, `Configure(string)`), `CraftingStationController` (API ใน File Structure), `CraftingHud` (API ใน File Structure), `ChromaDemo.EditorTools.Plan8PrefabBuilder` (`BuildCraftingTable()`, `BuildRoyalAltar()`, `BuildAll()`, consts)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `CraftingStationTests.cs`**

ใช้ harness แบบ `ItemInteractorTests` (`InputTestFixture`, `Keyboard`/`Mouse`, floor cube, NetworkManager + `Network/NetworkPlayer` + `Network/FarmManager` `ConfigureServer(FarmRules.DefaultPlotCount, false, false)` + `Network/EconomyManager` `ConfigureServer(100, ...)`; `WaitForPlayer()`; `PlacePlayer(pos, yaw, pitch)`; `_interactor`-style FPC = `_player.GetComponent<FirstPersonController>()`; `_inventory` = `_player.GetComponent<PlayerInventory>()`) + instantiate `Resources.Load<GameObject>("Crafting/CraftingTable")` ที่ `Vector3.zero` Name `"TestCraftingTable"` → `_controller = table.GetComponent<CraftingStationController>()`, `_hud = table.GetComponentInChildren<CraftingHud>(true)` พอร์ต **47955** (helper `FaceTable()` = `PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f)`)

```csharp
[UnityTest]
public IEnumerator Prefabs_ExistWithContract_AndCraftingWorksWithoutTableInScene()
{
    // Loose table without any session/player must stay silent and never throw.
    var loose = new GameObject("LooseTable");
    loose.AddComponent<BoxCollider>();
    loose.AddComponent<CraftingTableView>();
    CraftingStationController looseController = loose.AddComponent<CraftingStationController>();
    yield return null;
    Assert.IsFalse(looseController.RefreshPrompt().HasTarget);
    Assert.IsFalse(looseController.IsPanelOpen);
    Assert.IsFalse(looseController.TryInteract());
    Object.Destroy(loose);
    yield return null;

    GameObject tablePrefab = Resources.Load<GameObject>("Crafting/CraftingTable");
    Assert.IsNotNull(tablePrefab, "Missing Resources/Crafting/CraftingTable.prefab (run ChromaDemo/Plan8/Rebuild Plan 8 Prefabs).");
    BoxCollider box = tablePrefab.GetComponent<BoxCollider>();
    Assert.IsNotNull(box);
    Assert.AreEqual(new Vector3(0f, 0.5f, 0f), box.center);
    Assert.AreEqual(new Vector3(1.6f, 1.0f, 0.9f), box.size);
    Assert.IsFalse(box.isTrigger);
    Assert.AreEqual("CraftingTable", tablePrefab.name);
    CraftingTableView marker = tablePrefab.GetComponent<CraftingTableView>();
    Assert.IsNotNull(marker);
    Assert.AreEqual("workbench", marker.StationId);
    Assert.IsNotNull(tablePrefab.GetComponent<CraftingStationController>());
    Assert.IsNotNull(tablePrefab.GetComponentInChildren<CraftingHud>(true));
    Transform body = tablePrefab.transform.Find("Body");
    Assert.IsNotNull(body);
    Assert.IsNull(body.GetComponent<Collider>(), "Body is visual only; the root BoxCollider is the interaction target.");
    Assert.IsNotNull(body.GetComponent<MeshRenderer>());

    GameObject altarPrefab = Resources.Load<GameObject>("Ending/RoyalAltar");
    Assert.IsNotNull(altarPrefab, "Missing Resources/Ending/RoyalAltar.prefab");
    BoxCollider altarBox = altarPrefab.GetComponent<BoxCollider>();
    Assert.IsNotNull(altarBox);
    Assert.AreEqual(new Vector3(0f, 0.8f, 0f), altarBox.center);
    Assert.AreEqual(new Vector3(2.4f, 1.6f, 1.2f), altarBox.size);
    Assert.IsNotNull(altarPrefab.GetComponent<DungeonFinaleAltarView>());
    Assert.IsNotNull(altarPrefab.transform.Find("Body"));

    // No table in the scene: the server crafting API still works.
    StartHost(withTable: false);
    yield return WaitForPlayer();
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
    Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic"));
    Assert.AreEqual(1, _inventory.ManaPotions);
    yield return null;
}

[UnityTest]
public IEnumerator Prompt_LookingAtTable_OpensPanel_BlocksInputAndUnlocksCursor_EscCloses()
{
    StartHost(withTable: true);
    yield return WaitForPlayer();
    FaceTable();
    yield return WaitUntil(() => _controller.RefreshPrompt().IsActionable, 3f);
    Assert.AreEqual("Workbench: [E] Open crafting", _controller.CurrentPrompt.Text);
    Assert.IsTrue(_hud.IsPromptVisible);
    Assert.AreEqual("Workbench: [E] Open crafting", _hud.PromptText);

    Press(_keyboard.eKey);
    yield return WaitUntil(() => _controller.IsPanelOpen, 3f);
    Release(_keyboard.eKey);
    yield return null;
    Assert.IsTrue(_hud.IsOpen, "Opening the table must show the crafting panel.");
    Assert.IsTrue(_fpc.IsInputBlocked);
    Assert.IsFalse(_fpc.IsCursorLocked);
    Assert.IsFalse(_hud.IsPromptVisible);

    Press(_keyboard.escapeKey);
    yield return WaitUntil(() => !_controller.IsPanelOpen, 3f);
    Release(_keyboard.escapeKey);
    yield return null;
    Assert.IsFalse(_hud.IsOpen);
    Assert.IsFalse(_fpc.IsInputBlocked);
    Assert.IsTrue(_fpc.IsCursorLocked);
}

[UnityTest]
public IEnumerator Panel_ClickRow_CraftsThroughServer_AndRowRefreshes()
{
    StartHost(withTable: true);
    yield return WaitForPlayer();
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
    Assert.IsTrue(_controller.OpenPanel());
    yield return null;
    int tonicRow = RecipeDatabase.IndexOf("mana_tonic");
    int charmRow = RecipeDatabase.IndexOf("slime_gel_charm");
    Assert.AreEqual(6, _hud.RowCount);
    Assert.AreEqual(2, tonicRow);
    Assert.IsTrue(_hud.IsRowActionable(tonicRow));
    Assert.AreEqual("Mana Tonic (Mana Slime Gel x2 -> Mana Potion x1)", _hud.GetRowText(tonicRow));
    Assert.IsFalse(_hud.IsRowActionable(charmRow));
    Assert.AreEqual("Slime Gel Charm: Need Mana Slime Gel x3 + Rice x2", _hud.GetRowText(charmRow));
    StringAssert.StartsWith("Parts: Gel 2  Feather 0  Shell 0  Shard 0  |  Rice 0  |  Weight 1.0/10.0", _hud.InventoryText);

    _hud.ClickRow(tonicRow);
    yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
    Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    yield return null;
    Assert.IsFalse(_hud.IsRowActionable(tonicRow));
    Assert.AreEqual("Mana Tonic: Need Mana Slime Gel x2", _hud.GetRowText(tonicRow));

    _hud.ClickRow(tonicRow); // not actionable: clicking must do nothing
    yield return null;
    Assert.AreEqual(1, _inventory.ManaPotions);

    _hud.ClickClose();
    yield return WaitUntil(() => !_controller.IsPanelOpen, 3f);
    yield return null;
    Assert.IsFalse(_hud.IsOpen);
    Assert.IsTrue(_fpc.IsCursorLocked);
    Assert.IsFalse(_fpc.IsInputBlocked);
}

[UnityTest]
public IEnumerator Panel_GameOver_ShowsClosedPrompt_NotActionable_AndRowsShowClosed()
{
    StartHost(withTable: true);
    yield return WaitForPlayer();
    Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
    Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
    FaceTable();
    yield return WaitUntil(() => _controller.RefreshPrompt().HasTarget, 3f);
    CraftPrompt prompt = _controller.CurrentPrompt;
    Assert.AreEqual(ItemActionResult.GameOver, prompt.Status);
    Assert.IsFalse(prompt.IsActionable);
    Assert.AreEqual("Shop closed - game over", prompt.Text);
    Assert.IsFalse(_controller.TryInteract());
    Press(_keyboard.eKey);
    yield return null;
    Release(_keyboard.eKey);
    yield return null;
    Assert.IsFalse(_controller.IsPanelOpen, "E must not open the panel while game over.");

    Assert.IsFalse(_controller.TryInteract());
    Assert.IsTrue(_controller.OpenPanel()); // direct open is still safe; nothing can be crafted
    yield return null;
    Assert.AreEqual("Shop closed - game over", _hud.GetRowText(RecipeDatabase.IndexOf("mana_tonic")));
    Assert.IsFalse(_hud.IsRowActionable(RecipeDatabase.IndexOf("mana_tonic")));
    _hud.ClickRow(RecipeDatabase.IndexOf("mana_tonic"));
    yield return null;
    Assert.AreEqual(0, _inventory.ManaPotions);
    Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
    _controller.ClosePanel();
    yield return null;
}

[UnityTest]
public IEnumerator OutOfRange_FacingAway_AndCursorUnlocked_GiveNoPrompt()
{
    StartHost(withTable: true);
    yield return WaitForPlayer();
    PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing away from the table
    yield return null;
    Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
    Assert.IsFalse(_controller.TryInteract());

    PlacePlayer(new Vector3(0f, 0.05f, 7f), 180f, 15f); // table is 7 m away (> 4 m range)
    yield return null;
    Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
    Assert.IsFalse(_controller.TryInteract());
    Press(_keyboard.eKey);
    yield return null;
    Release(_keyboard.eKey);
    yield return null;
    Assert.IsFalse(_controller.IsPanelOpen);

    FaceTable();
    yield return WaitUntil(() => _controller.RefreshPrompt().IsActionable, 3f);
    _fpc.UnlockCursor(); // Esc unlocks the cursor
    yield return null;
    Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
    Assert.IsFalse(_controller.TryInteract());
    Press(_keyboard.eKey);
    yield return null;
    Release(_keyboard.eKey);
    yield return null;
    Assert.IsFalse(_controller.IsPanelOpen);
    _fpc.LockCursor();
}
```
หมายเหตุ: `OpenPanel()` ต้องเรียก `ResolveLocalPlayer()` ก่อนเสมอ (ให้เรียกได้แม้ยังไม่เคย RefreshPrompt ในเฟรมเดียวกัน); `CraftingHud.Open()` ต้องซ่อน prompt panel

- [ ] **Step 2: รันเทสต์ให้เห็นว่า FAIL**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftingStationTests" -o TestResults/plan8-task4-red.xml`
Expected: FAIL — `CraftingTableView`, `CraftingStationController`, `CraftingHud` ไม่มี + prefab ยังไม่มี

- [ ] **Step 3: สร้าง 3 runtime components ตาม Interfaces**

- `CraftingTableView` ตาม Interfaces
- `CraftingHud`: `Awake` สร้าง UI ด้วยโค้ด (โครงสร้าง/ชื่อ const ใน File Structure; `CraftingPromptPanel` bottom-center y=260 ขนาด 620×44 พื้นดำ alpha 0.55 + `PromptText` 20; `CraftingPanel` centre 760×460 พื้น `(0.03f, 0.05f, 0.09f, 0.88f)` + `TitleText` = `CraftRules.PanelTitleText` 24 Bold + `RecipeList` แถวต่อ recipe (สูง 54, `RowText` 16 x 12 w 500, `CraftButton` x 540 w 190 h 44 + `Label` = `CraftRules.CraftButtonLabel`) + `InventoryText` 15 + `CloseButton` (`CloseLabel`) — ปุ่ม `interactable` ตาม status; `Open` สร้าง/สร้างใหม่แถวถ้าจำนวนไม่ตรง `RecipeDatabase.Count`, ensure EventSystem (`EventSystem` + `InputSystemUIInputModule.AssignDefaultActions()` ถ้า `FindFirstObjectByType<EventSystem>() == null`) แล้ว `RefreshView`; `RefreshView`: `gameOver = economy != null && economy.IsGameOver`; `ctx = inventory.BuildCraftContext(farm, gameOver)`; ต่อแถว: `recipe = RecipeDatabase.FindByIndex(i)`, `outputGear = recipe.OutputKind == Gear ? ItemDatabase.Find(recipe.OutputItemId) : null`, `owned = recipe.OutputKind == Gear && outputGear != null && inventory.HasItem(recipe.OutputItemId)`, row text = `CraftRules.FormatRecipeRow(recipe, ctx, outputGear, owned)`, button interactable = `CraftRules.CheckCraft(...) == Ok`; `InventoryText = CraftRules.FormatInventoryLine(ctx)`; `ClickRow(i)`: ถ้าแถวมีอยู่และ `button.interactable` → `button.onClick.Invoke()`; `ClickClose()`: `closeButton.onClick.Invoke()`; `Close()` ซ่อน panel; `ShowPrompt(text)` เซ็ต `PromptText` + active ตาม non-empty; Canvas `enabled=false` จนกว่าจะมี prompt หรือ panel
- `CraftingStationController` ตาม Interfaces: `Awake` (`_hud = GetComponentInChildren<CraftingHud>(true)`, สร้าง `InputAction("CraftOpen", Button, "<Keyboard>/e")`, `InputAction("CraftClose", Button, "<Keyboard>/escape")`, subscribe HUD events); `ResolveLocalPlayer()`: วน `FindObjectsByType<NetworkManager>` เลือกตัวที่ `IsListening && LocalClient != null && LocalClient.PlayerObject != null` → `_inventory`, `_fpc`, `_camera = playerObject.GetComponentInChildren<Camera>(true)`; `EnsureManagers()`: หา spawned `FarmManager`/`EconomyManager` ที่ `NetworkManager == nm` (แบบเดียวกับ `ItemInteractor.EnsureEconomy`); `Update`: ไม่มี local player → clear prompt/ปิด panel แบบไม่แตะ FPC แล้ว return; panel open → `RefreshView`, `if (_closeAction.WasPressedThisFrame()) ClosePanel();` return; `!CursorAllows` → clear prompt; ไม่งั้น `prompt = EvaluatePrompt()`, `_hud.ShowPrompt(prompt.Text)`, ถ้า `prompt.IsActionable && _openAction.WasPressedThisFrame()` → `OpenPanel()`; `EvaluatePrompt()`: ต้องมี `_inventory.IsSpawned && _camera != null && _camera.gameObject.activeInHierarchy`; `Physics.RaycastNonAlloc` ระยะ `InteractRange` `~0` `QueryTriggerInteraction.Ignore`, ข้าม collider ที่เป็นของ local player (`candidate.transform == playerTransform || IsChildOf(playerTransform)`), เอา nearest → `GetComponentInParent<CraftingTableView>() != null` → `CraftRules.ResolveWorkbenchPrompt(gameOver, RecipeDatabase.Count)`; `OpenPanel()` ตาม pinned; `ClosePanel()` ตาม pinned; `HandleRecipeClicked(int row)`: `RecipeDefinition r = RecipeDatabase.FindByIndex(row); if (r != null && _inventory != null && _inventory.IsSpawned) _inventory.RequestCraft(r.Id);`; `OnDisable`/`OnDestroy`: ปิด panel/disable+dispose actions/unsubscribe

- [ ] **Step 4: สร้าง `Assets/Editor/Plan8PrefabBuilder.cs` แล้วรัน builder**

- `BuildCraftingTable()`: วัสดุ `Assets/Materials/Crafting/M_CraftingTable.mat` (URP/Lit `_BaseColor (0.45, 0.30, 0.18)`, Smoothness 0.05, Metallic 0) + root `CraftingTable` ที่ origin: `BoxCollider` center `(0,0.5,0)` size `(1.6,1.0,0.9)`, `CraftingTableView.Configure("workbench")`, `CraftingStationController` (`interactRange = 4`), ลูก `Body` (Cube primitive, ลบ collider, localPos `(0,0.5,0)`, localScale `(1.6,1.0,0.9)`, sharedMaterial), ลูก `CraftingHud` (`AddComponent<CraftingHud>()`) → `PrefabUtility.SaveAsPrefabAsset` ไป `Assets/Resources/Crafting/CraftingTable.prefab`, `DestroyImmediate(root)`
- `BuildRoyalAltar()`: วัสดุ `Assets/Materials/Ending/M_RoyalAltar.mat` (`_BaseColor (0.85, 0.72, 0.25)`) + root `RoyalAltar`: `BoxCollider` center `(0,0.8,0)` size `(2.4,1.6,1.2)`, `DungeonFinaleAltarView`, ลูก `Body` (Cube, ลบ collider, localPos `(0,0.8,0)`, localScale `(2.4,1.6,1.2)`, sharedMaterial) → save `Assets/Resources/Ending/RoyalAltar.prefab`
- `BuildAll()`: สร้างโฟลเดอร์ + `AssetDatabase.Refresh()` + เรียก 2 ตัว + `AssetDatabase.SaveAssets/Refresh()` + log `[Plan8PrefabBuilder] Built Assets/Resources/Crafting/CraftingTable.prefab + Assets/Resources/Ending/RoyalAltar.prefab` (ไม่มี NetworkObject จึงไม่ต้อง `RefreshNetworkObjectHash`; **ไม่เรียก builder อื่น/ไม่แตะฉาก**)
- รันเมนู `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs` (ตรวจ `unity status` ก่อน)

- [ ] **Step 5: รันเทสต์ให้ PASS**

Run: `unity test --mode PlayMode --filter "ChromaDemo.Tests.CraftingStationTests" -o TestResults/plan8-task4-green.xml`
Expected: PASS ทั้ง **5 methods**

- [ ] **Step 6: (ข้าม commit)**

---

### Task 5: ตรวจรับรวม — full PlayMode suite, ตรวจโหมด A, Placement Checklist, ตรวจรับมือ, รายงาน

**Files:** ไม่มีไฟล์โค้ดใหม่ — ตรวจ + บันทึกผล (อัปเดตท้ายไฟล์แผนนี้/รายงานส่งกลับ)

- [ ] **Step 1: ตรวจว่าไฟล์ต้องห้ามไม่ถูกแตะ (เทียบกับ `Backups/2026-12-16-pre-plan8/`)**

เทียบ SHA256/hash ของ: `Assets/Scenes/Coop_Test.unity`, `Assets/Scenes/Phase1_Test.unity`, `Assets/Scenes/Art/*`, `Assets/Art/**`, `Assets/Resources/Dungeon/Rooms/*.prefab`, `Assets/Resources/Network/Monsters/*.prefab`, `Assets/Resources/Items/*.asset`, `Assets/Resources/Monsters/*.asset`, `Assets/Scripts/Audio/*`, `Assets/Editor/AudioNetPrefabBuilder.cs`, `Assets/Editor/CoopTestSceneBuilder.cs`, `Assets/Editor/NetworkPlayerPrefabBuilder.cs`, `Assets/Editor/DungeonManagerPrefabBuilder.cs`, `Assets/Editor/ItemCatalogBuilder.cs`, `Assets/Resources/Network/NetworkPlayer.prefab`, `Assets/Resources/Network/DungeonManager.prefab`
Expected: **ทุกไฟล์เหมือน backup ทุกไบต์**; ไฟล์ที่เปลี่ยน/เพิ่มมีเฉพาะใน File Structure (Plan 8)

- [ ] **Step 2: รัน full PlayMode suite**

Run: `unity test --mode PlayMode -o TestResults/plan8-full.xml` (ต้องไม่มี Editor อื่นเปิดโปรเจกต์เดียวกัน; ถ้ามีให้ใช้ Test Runner ของ Editor นั้น)
Expected: **failed=0, skipped=0**; passed = (จำนวน passed ล่าสุดก่อน Plan 8 เช่น 459) + **33**; ไม่มี `LogError` ใหม่ในเส้นทางที่เทสต์แตะ; `CombatInteractorTests` method ที่แก้ผ่าน

- [ ] **Step 3: ตรวจ Placement Checklist กับฉากจริง (โดยไม่แก้ฉาก)**

- เปิด `Coop_Test.unity` แบบอ่าน: ยืนยันว่าไม่มี error เมื่อยังไม่มี `CraftingTable` (PlayerHud/ItemInteractor เดิมทำงาน; `CraftingStationController` ไม่มีในฉาก → ไม่มีอะไรค้าง) — ถ้าไฟล์ฉากถูกแก้โดยไม่ได้ตั้งใจให้ revert จาก backup ทันที
- บันทึก Placement Checklist (หัวข้อด้านบน) ลงรายงานให้ผู้ใช้/Dr.animal

- [ ] **Step 4: ตรวจรับมือ 2 อินสแตนซ์ (หลังผู้ใช้วาง `CraftingTable.prefab` ในฉากบ้านแล้ว — ถ้ายังไม่วาง ให้ข้ามข้อ 2–4 และระบุในรายงาน)**

1. host กด Create Room, client Join → host Start → เข้า Playing; รอค้างคืน (หรือปรับ day duration) ลงดัน ชั้น 1–2 เก็บ Mana Slime Gel; กลับออกทาง Exit (หรือปล่อยให้จบวัน) → เช้าวันถัดไป
2. เดินไปที่โต๊ะทำงาน (ตำแหน่งที่ผู้ใช้วาง) → เห็น prompt `"Workbench: [E] Open crafting"` → กด E → แผง WORKBENCH เปิด, เมาส์ปล่อย, เดินไม่ได้; แถว `Mana Tonic (Mana Slime Gel x2 -> Mana Potion x1)` กด Craft ได้ (ถ้ามี gel 2) → `Potions +1`, gel ลดลง, แถวเปลี่ยนเป็น `Need ...`; แถวที่ของไม่พอปุ่มกดไม่ได้; กด Close/Esc → กลับมาเดินได้
3. คราฟต์ `Slime Gel Charm` (ต้องมี gel 3 + Rice 2 — ขายข้าว/เก็บข้าวก่อน) → `Hand: Slime Gel Charm`, น้ำหนักขึ้น 0.5; ให้ client ยืน рядом (≤4 ม.) แล้ว host กด F → client เสียมานา 20 (เห็น `Mana: ..` ลด), host ได้มานาครึ่งคืน, client รู้สึกถูกดูด (HUD) — นี่คือ "สกิลโดนเพื่อน"
4. ใช้ Storm Staff (ซื้อจากร้านไอเทม) ตอนมีข้าวสุก ≥1 แปลง และ client ยืนในระยะ 6 ม. → ข้าวทุกแปลงสุกถูกเก็บ + client ถูกผลักออกไปและ Stamina ลด 15; ใช้ Water Sprayer ตอนมีเพื่อนอยู่ใกล้ → เพื่อนถูกผลักเล็กน้อย + Stamina ลด 5; ใส่ Mana Root Ring แล้วยืนใกล้แปลงที่หว่านแล้ว+เพื่อนในระยะ → ทุก 2 วิ แปลงถูกรด, เพื่อน Stamina ลด 8
5. คราฟต์ Water Crab Charm (shell 3 + Rice 2) → ใช้ F ตอนมีชิ้นส่วนในกระเป๋า → `FarmHud` Fertilizer เพิ่มตามจำนวนถุง, ชิ้นส่วนลด; ไปConverting ตอนกลางคืน/ฟาร์มปิด → ใช้ไม่ได้ (ไม่มีอะไรเปลี่ยน)
6. ลงถึงชั้น 5 (host+client ช่วยกันตี Royal Warden จนตาย) → เดินไปเล็งแท่น Altar → prompt `"Take the royal blade: [E]"` → host กด E → ทั้งสองฝั่งเห็น EndingPanel `ENDING - The Royal Blade is reclaimed` + `Player 1 raises the Royal Blade...` (client เห็นข้อความรอ host), ไม่ auto-return; host กด `Return to Lobby` → กลับ Lobby; host กด Start → รอบใหม่สะอาด (ไม่มี ending ค้าง, แท่น sealed อีกครั้ง)
7. ไม่มี `LogError` ใน Player.log/Console (ยกเว้น warning ที่ตั้งใจ); บันทึกผลท้ายแผน/รายงาน

- [ ] **Step 5: รายงานกลับเซสชัน `12323fe1-6446-4aad-9fcc-aa64b50082bb`** — ตำแหน่งไฟล์แผน/ผล, สรุป, Placement Checklist, คำถาม/สิ่งที่ต้องตัดสินใจ, ชื่อไฟล์ XML ของ full suite, ข้อจำกัด

---

## จุดต่อยอดกับ Plan 9 / Plan 10 (ออกแบบไว้ในแผนนี้แล้ว)

- **Plan 9 — เซฟ/โหลด (host เก็บเซฟ):**
  - ต่อผู้เล่น: `_items` รวม crafted charms (บันทึกเป็น **id** ไม่ใช่ index — `ItemDatabase` ตอนนี้รวม `Items` + `CraftedItems` เรียง Id ใหม่ รายการ index เปลี่ยนจาก Plan 7), `_parts` (ชิ้นส่วนที่เหลือจากการคราฟต์/compost), `_manaPotions` (รวมจาก `mana_tonic`), `_selectedIndex`, `_mana`, `_stamina`, `_bagLevel` — ใช้ API เดิม (`ConfigureServer`, `ServerResetForNewRound`, `ServerAddMonsterPart` ฯลฯ)
  - ทีม: `FarmManager._fertilizerStock` (ปุ๋ยจากคราฟต์/compost) + `_riceStock` + `_seedStock` — เซฟ/คืนผ่าน `ServerAddFertilizer`/`ServerAddSeeds` หรือเพิ่ม method คืนค่า
  - ข้อมูลนิ่ง: recipes/items เป็น SO asset (ไม่ต้องเซฟ); ending เป็น run-scoped (`DungeonManager.Ending`, `LobbyManager.Ending` ถูกล้างตอนกลับ Lobby/เริ่มรอบใหม่) — ถ้าต้องการบันทึก "เคยปลดล็อกตอนจบซ่อนแล้ว" ให้ Plan 9 เก็บ flag ในโปรไฟล์เซฟจาก `LobbyManager.EndingShown(GameEnding.RoyalBlade)` (ไม่ทำในแผนนี้); ไวป์ (`GameOverReason.Wipe`) ยังคงต้องล้างเซฟทั้งเกมตาม Plan 7
- **Plan 10 — HUD เต็ม/ศิลป์/เสียง/สมดุล:**
  - ค่าตัวเลขทั้งหมดอยู่ที่ `ItemRules` (Plan 8 constants), `CraftRules.CompostCost`, และ `CraftCatalogBuilder` (ไอเทม/สูตร: น้ำหนัก มานา รัศมี จำนวน/วัตถุดิบ) — ปรับสมดุลได้ที่เดียว
  - เปลี่ยน greybox `CraftingTable.prefab`/`RoyalAltar.prefab` เป็นโมเดลจริงโดยคง contract (collider + marker/controller/HUD) — ทำในฉาก/โฟลเดอร์ศิลป์ของผู้ใช้; ข้อความทั้งหมดใน `CraftRules`/`EndingRules`/`ItemRules` เปลี่ยนเป็นไทย/ฟอนต์ไทยได้ที่นี่
  - events สำหรับ VFX/SFX (ฝั่ง server): `PlayerInventory.SkillAreaApplied(ulong caster, ItemEffectKind effect, int affected)`, `PlayerInventory.Crafted(ulong clientId, string recipeId, ItemActionResult result)`, `DungeonManager.EndingReached(GameEnding, ulong)`, `DungeonManager.BossDefeatedEvent` (เดิม), `LobbyManager.EndingShown(GameEnding)` (ทุกฝั่ง), `CraftingStationController` เปิด/ปิดแผง (local) — ใช้เล่นเสียง/เอฟเฟกต์ได้ทันที
  - เอฟเฟกต์ภาพ建議: Storm = วงลม/ใบไม้, Sprayer = ละอองน้ำ, Ring = เส้นรากรอบตัว, ManaSiphon = เส้นมานาจากเพื่อนเข้าใช้, Compost = ควันเขียว, Altar = แสงทองตอน actionable, Ending = แสง/ฉากจบ

## ข้อเสนอประสานทีม (แจ้ง lusiO / Dr.animal)

- **lusiO (เสียง — แผนนี้ไม่แตะ `Assets/Scripts/Audio/*` และ `AudioNetPrefabBuilder.cs`):**
  - ⚠️ **`AudioSettingsStore.PlaybackEnabled` default = `false` (`DefaultPlaybackEnabled = false`, key `mh.audio.playback`) — อย่าลืมคงค่า default นี้ไว้** (เกมเงียบจนผู้เล่นเปิดเอง) และอย่า flip เป็น true ในฉาก/เทสต์; เสียงใหม่ทั้งหมดต้องผ่าน `Sfx.Play2D`/`AudioNet` + volume channels เดิม (`AudioSettingsStore.Sfx` ฯลฯ) จึงจะเงียบตาม gate เดิม
  - จุดผูกเสียง (server-side events): `PlayerInventory.SkillAreaApplied` → Storm gust / Sprayer spray / Ring root pulse / ManaSiphon / Compost; `PlayerInventory.Crafted` → สำเร็จ (`AiResult Ok` → confirm) / ปฏิเสธ (`error`); `CraftingStationController` เปิด/ปิดแผง (local, ใช้ `SfxId.UiPanelOpen`/`UiPanelClose` เดิมได้); `DungeonManager.EndingReached` → claim blade; `LobbyManager.EndingShown(GameEnding.RoyalBlade)` → fanfare/ambience เปลี่ยน (ทุกฝั่ง อ่าน NetworkVariable `Phase == Ending`)
  - เสนอ `SfxId` ใหม่ (reserve ต่อจาก `DngRelicPickup = 53`, ไม่ renumber ของเดิม — เป็นข้อเสนอเท่านั้น แผนนี้ไม่เพิ่ม enum): `SfxCraftOpen = 90, SfxCraftSuccess = 91, SfxCraftDenied = 92, SfxStormGust = 93, SfxWaterSpray = 94, SfxRootPulse = 95, SfxManaSiphon = 96, SfxCompost = 97, SfxRoyalBladeClaim = 98, SfxEndingFanfare = 99`
  - `CraftingHud`/`EndingPanel` เป็น uGUI canvas แยก (`CraftingCanvas` อยู่ใต้ `CraftingTable` prefab; `EndingPanel` อยู่ใต้ `LobbyHud/LobbyCanvas`) — ไม่แตะ contract `AudioSettingsPanel`/`LobbyHud` เดิม (แค่เพิ่ม panel)
- **Dr.animal (environment/art/prefab — แผนนี้ไม่แตะไฟล์ศิลป์/ฉาก/prefab เดิม):**
  - prefab ของระบบใหม่ (greybox สร้างโดย `Plan8PrefabBuilder`, เมนู `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs`): `Assets/Resources/Crafting/CraftingTable.prefab` และ `Assets/Resources/Ending/RoyalAltar.prefab` — contract ที่ต้องคงถ้า re-skin/ย้าย: `CraftingTable` root มี `BoxCollider` (1.6×1.0×0.9 center y 0.5) + `CraftingTableView` (`stationId "workbench"`) + `CraftingStationController` + ลูก `CraftingHud` (Canvas/ข้อความสร้างด้วยโค้ด) + ลูก `Body` (visual ไม่มี collider); `RoyalAltar` root มี `BoxCollider` (2.4×1.6×1.2 center y 0.8) + `DungeonFinaleAltarView` + ลูก `Body`
  - Placement Checklist (ผู้ใช้วางเอง): `CraftingTable.prefab` ในฉากบ้าน (`Coop_Test`) แนะนำ `(8.0, 0, 3.0)` yaw 90 (ฝั่งผนังตะวันออก ว่างจากนา/ร้าน) — ปรับได้ตามศิลป์; `RoyalAltar.prefab` ไม่ต้องวางใน `Coop_Test` (แท่นเดิม `Altar` ใน `Room_Finale.prefab` ใช้ได้แล้ว มี `DungeonFinaleAltarView` + `BoxCollider` local `(0,0,4.2)`) — ใช้เฉพาะเมื่อ `Room_Finale` เปลี่ยนเป็นงานศิลป์ใหม่ที่ไม่มีแท่น: วางที่ local `(0,0,4.2)`
  - ถ้า `Room_Finale.prefab` ถูกเปลี่ยน: ต้องคง `Altar` (`DungeonFinaleAltarView` + collider ที่ raycast 4 ม. ชนถึง) ภายในห้อง 12×12 เดิม และไม่เปลี่ยนจุดเกิด/จุด stairs/MonsterSpawn (อิง `DungeonRules`/`MonsterRules` เดิม)
  - asset ข้อมูลอยู่แยกจาก prefab: `Assets/Resources/CraftedItems/*.asset` (3 ไอเทม), `Assets/Resources/Crafting/Recipes/*.asset` (6 สูตร) — เปลี่ยนตัวเลข/ชื่อได้ผ่าน `CraftCatalogBuilder`; ไม่แตะ `Assets/Resources/Items/*.asset` เดิม, `Resources/Dungeon/Rooms/*`, `Resources/Network/Monsters/*`

## ข้อเสนอ/สิ่งที่ต้องตัดสินใจ (สรุปสำหรับเจ้าของเกม)

1. **UX โต๊ะคราฟต์:** เลือก **กด E ที่โต๊ะ → เปิดแผงสูตร (ปุ่ม Craft ต่อแถว + Close/Esc)** โดย prefab `CraftingTable.prefab` ต้องถูกลากวางในฉากบ้านเอง (โหมด A) — ถ้าอยากได้แบบ minimalist กว่านี้ (เช่น กด E คราฟต์สูตรถัดไปที่ทำได้ทันทีโดยไม่เปิดแผง) บอกได้ก่อน implement; ถ้าไม่วางโต๊ะในฉาก ระบบคราฟต์ยังใช้ผ่าน API/เทสต์ได้แต่ผู้เล่นกดจากฉากไม่ได้
2. **สกิลโดนเพื่อน = ไม่ทำ HP/dmgt แต่ผลัก/รีด Stamina/ดูดมานา:** Storm ผลัก 3 ม. + รีด Stamina 15 + ดาเมจมอน 12; Sprayer ผลัก 1.5 ม. + รีด Stamina 5 + มอนช้า 0.5× 4 วิ; Ring ฉุด Stamina เพื่อน 8 + มอนช้า 0.25× 2 วิ; Slime Charm ดูดมานาเพื่อน 20/คน ได้คืน 50%; Storm Feather Charm ผลัก 2.5 ม. + รีด Stamina 10 — ยืนยันตัวเลข/ยืนยันว่าไม่ต้องมีดาเมจเพื่อน (ถ้าต้องการแกล้งกันแรงขึ้นหรือดาเมจเพื่อน ปรับที่ `ItemRules` + เพิ่มเทสต์ก่อน)
3. **ใช้สกิลได้เมื่อฟาร์มเปิดเท่านั้น (คงกฎ `FarmClosed` เดิม):** Storm/Sprayer/Compost ใช้ไม่ได้ตอนกลางคืน/ในดันเจี้ยน/ตอนฟาร์มถูกยึด (กันเทสต์ Plan 5 พัง) — ส่วน crafted charms (`ManaSiphon`, `GustBurst`) ใช้ได้ทุกที่แม้ฟาร์มปิด, Ring pulse ทำงานเฉพาะฟาร์มเปิดและมีแปลง Seeded ในระยะ — ยืนยันรับได้ หรือต้องการโหมด "ปล่อยสกิลในดันเจี้ยนตอนกลางคืนได้ (ไม่มีผลกับนา)" ในรอบถัดไป
4. **สูตร/อัตราแปรรูป:** 6 สูตร (ตารางใน Task 1) + compost 2 gel/3 feather/2 shell/1 shard ต่อปุ๋ย 1 ถุง — ยืนยันตัวเลข (เช่น slime charm ใช้ gel 3 + Rice 2, crab charm shell 3 + Rice 2, bird charm feather 3 + gel 1, mana tonic gel 2 → potion 1, compost_bag shell 1 + gel 1 → 2 ถุง, crown_compost shard 1 → 3 ถุง)
5. **ดาบราชวงศ์/ตอนจบ:** กด E ที่แท่นหลังบอสตาย → ได้ "Royal Blade" เป็น **ending state + ผู้ถือ (Player N)** ไม่เพิ่มไอเทมลงกระเป๋า (เลี่ยงปัญหาเกินน้ำหนัก) → `LobbyPhase.Ending` แสดง `EndingPanel` (ไม่ auto-return; host กด Return to Lobby → Start รอบใหม่รีเซ็ตหมด) และending ไม่นับเป็น game over/ไม่แตะ `EconomyManager`; ถ้าไม่มี Lobby (harness) ending คงอยู่จนจบ run — ยืนยัน หรืออยากให้ auto-return/ใส่ดาบเป็นไอเทม/ให้เพื่อนที่เหลือเล่นต่อหลังมีคนถือดาบ
6. **ตำแหน่ง asset ใหม่ (โหมด A):** ไอเทมคราฟต์อยู่ `Resources/CraftedItems` + สูตรอยู่ `Resources/Crafting/Recipes` (`ItemDatabase` โหลด 2 โฟลเดอร์รวม เรียง Id ใหม่ → index ของ `CarriedItem` เปลี่ยน แต่ยังไม่มีเซฟなのでไม่มีข้อมูลเก่าเสีย; Plan 9 ต้องเซฟเป็น id) — ยืนยันไม่ต้องย้ายเข้า `Resources/Items` เดิม

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §4 (คราฟต์ที่บ้าน, ไอเทมสกิล 2 ประเภท+ข้อดีข้อเสีย, ตอนจบซ่อน) → Task 1 (recipes/items/flags), Task 2 (`ServerCraft`, skills), Task 3 (ending), Task 4 (table); §5.3 (rarity/สกิลโดนเพื่อน/สกิลใช้กับนา: พายุ/พ่นน้ำ/แปรรูปชิ้นส่วนมอนเป็นปุ๋ย/ไอเทมจากมอนได้สกิลบางส่วน) → Task 1 (Effect/recipes/table), Task 2 (Storm/Sprayer/Ring area effects + ManaSiphon/GustBurst/CompostParts), Task 4 (prompt/UI), Task 5 (manual 2–5); §5.4 มานา (ยามานาคราฟต์จาก ManaSlimeGel) → `mana_tonic` recipe + Task 2 tests; §5.5 ดันเจี้ยนชั้น 5/ตอนจบซ่อน (ดาบราชวงศ์) → Task 1 (`ResolveFinaleAltarPrompt` 4-arg), Task 3 (DungeonManager claim/Interactor/Lobby/HUD), Task 5 (manual 6) + Placement Checklist `RoyalAltar.prefab`; §5.6 งานนา (ปุ๋ยโตทันที +50% ผ่าน `ServerAddFertilizer` เดิม) → `CompostParts`/ Fertilizer outputs + `FarmManager` เดิม; §5.8 แยกข้อมูล SO → `RecipeDefinition`/`ItemDefinition` assets + builders; §7 → ข้อเสนอ/สิ่งที่ต้องตัดสินใจ; แบบ A (ห้ามแตะฉาก/ศิลป์/prefab เดิม, prefab ระบบใหม่ + checklist, ไม่พังเมื่อไม่มี object) → Global Constraints + Placement Checklist + Task 4/5; hooks Plan 9/10 → หัวข้อจุดต่อยอด; ข้อเสนอทีม (lusiO PlaybackEnabled default false, Dr.animal placement/prefab) → หัวข้อประสานทีม
- **ตัวเลข tests:** ใหม่ 11 (T1: 4+4+3) + 9 (T2: 3+6) + 8 (T3: 3+2+3) + 5 (T4) = **33 methods**; แก้เทสต์เดิม 1 method (`CombatInteractorTests`, ไม่นับเป็นของใหม่) — คาดหวัง passed = (passed ล่าสุดก่อน Plan 8 เช่น 459) + 33, failed 0, skipped 0
- **Step scan:** ทุก task มี test-first → fail → implement (signature/อัลกอริทึม/ค่า pinned/ตาราง) → pass → (ข้าม commit เพราะไม่มี git); ไม่มี "TBD/handle edge cases"; ระบุไฟล์/ชื่อเมธอด/field/ข้อความ/ค่า/พอร์ต/คำสั่งรัน/prefab contract ครบ; ส่วนที่เหลือให้ implementer เขียนตาม signature + pinned algorithm
- **Type consistency:** `CraftIngredient`/`CraftContext`/`CraftPrompt`/`RecipeDefinition`/`RecipeDatabase`/`CraftRules`/`CraftingTableView`/`CraftingStationController`/`CraftingHud`, `GameEnding`/`EndingRules`, `PlayerInventory.ServerCraft/RequestCraft/ServerCraftByIndex/ServerRemoveMonsterPart/BuildCraftContext/Crafted/SkillAreaApplied/ServerDrainStamina/ServerUseManaSiphon/ServerUseGustBurst/ServerUseCompostParts/ApplyAreaSkill/ApplyRingRoots/PushOtherPlayers/ApplyMonsterArea`, `MonsterAgent.IsSlowed/SlowMultiplier/ServerApplySlow`, `DungeonManager.Ending/HasEnding/EndingHolderClientId/EndingReached/ServerClaimRoyalBlade/RequestClaimRoyalBlade`, `LobbyManager.Ending/EndingHolderNumber/EndingShown/HandleDungeonEnding`, `LobbyHud.IsEndingPanelVisible/EndingTitleText/EndingBodyText/EndingHintText`, `DungeonRules.ResolveFinaleAltarPrompt(..., GameEnding)`, `Plan8PrefabBuilder.BuildCraftingTable/BuildRoyalAltar/BuildAll` ใช้ชื่อ/ชนิด/ค่าเดียวตลอดทุก task และใน Placement Checklist
- **Review Focus:** ครบ 5 ข้อ แต่ละข้อมีเทสต์ใน task ที่เป็นเจ้าของโค้ด (ดูรายการในหัวข้อ Review Focus) + manual acceptance ใน Task 5
- **Proportion:** แผนเน้น signature/ค่า/ตาราง/test assertions/อัลกอริทึมที่ตัดสินไม่ได้; ไม่เขียน body เต็มของทุกเมธอด (เหลือให้ implementer เขียนตาม signature + pinned algorithm); full test code เฉพาะ Task 1 (pure rules) — Task 2–4 ให้ method + assertion หลัก

---

## ผลการ implement (2026-12-16, Native execution — บันทึกโดยผู้ implement)

- **สถานะ:** ทำครบ Task 1–5 ตามแผน (TDD RED→GREEN ทุก task; ไม่มี git → ข้าม commit); สำรองก่อนเริ่มที่ `Backups/2026-12-16-pre-plan8/`; ledger: `.superpowers/sdd/2026-12-16-crafting-skills-ending/progress.md`
- **Full PlayMode suite (GUI Editor pipeline, Unity 6000.3.30f1):** baseline ก่อนเริ่ม **465/465** (ไม่ใช่ 459 — ทีมเพิ่มเทสต์ไว้ 6 ตัว) → สุดท้าย **total=500 passed=500 failed=0 skipped=0** (log `Backups/test-logs/p8-full-final-155438.log`) = 465 + 35 methods ใหม่ (33 ตามแผน + 2 เทสต์จากการ review: `CraftingHostTests.CraftedGear_CannotBeBoughtFromShops`, `CraftingStationTests.Panel_ClosesWhenPlayerIsTeleportedAway_AndRestoresInput`)
- **ไฟล์ใหม่ (runtime):** `Assets/Scripts/Crafting/{CraftTypes,RecipeDefinition,RecipeDatabase,CraftRules,CraftingTableView,CraftingStationController,CraftingHud}.cs`, `Assets/Scripts/Ending/{EndingTypes,EndingRules}.cs`, `Assets/Scripts/Items/{PlayerInventoryCrafting,PlayerInventorySkills}.cs`
- **ไฟล์ใหม่ (editor):** `Assets/Editor/{CraftCatalogBuilder,Plan8PrefabBuilder}.cs`
- **ไฟล์ใหม่ (tests):** `Assets/Tests/PlayMode/{CraftRulesTests,ItemSkillRulesTests,EndingRulesTests,CraftingHostTests,ItemSkillsHostTests,EndingHostTests,EndingInteractorTests,EndingHudTests,CraftingStationTests}.cs`
- **ไฟล์แก้ (runtime, additive):** `Items/{ItemTypes,ItemRules,ItemDatabase,PlayerInventory}.cs`, `Combat/MonsterAgent.cs`, `Dungeon/{DungeonTypes,DungeonRules,DungeonManager,DungeonInteractor}.cs`, `Lobby/{LobbyTypes,LobbyManager,LobbyHud}.cs`
- **ไฟล์แก้ (tests):** `CombatInteractorTests.cs` — rewrite 1 method `Interact_Altar_AfterBossDefeated_ShowsRoyalBladePrompt_AndClaims`
- **Generated by builders (new folders only):** `Assets/Resources/CraftedItems/*.asset` (3), `Assets/Resources/Crafting/Recipes/*.asset` (6), `Assets/Resources/Crafting/CraftingTable.prefab`, `Assets/Resources/Ending/RoyalAltar.prefab`, `Assets/Materials/Crafting/M_CraftingTable.mat`, `Assets/Materials/Ending/M_RoyalAltar.mat`
- **โหมด A / ไฟล์ต้องห้าม:** เทียบ SHA256 กับ backup — 0 ไฟล์ต้องห้ามเปลี่ยน (`Coop_Test.unity`, `Room_*.prefab`, `Monster_*.prefab`, `Resources/Items/*.asset`, `Assets/Scripts/Audio/*`, `AudioNetPrefabBuilder.cs`, `CoopTestSceneBuilder.cs`, `NetworkPlayerPrefabBuilder.cs`, `DungeonManagerPrefabBuilder.cs`, `ItemCatalogBuilder.cs`, `NetworkPlayer.prefab`, `DungeonManager.prefab`, `DefaultNetworkPrefabs.asset`, `Art/**`, `Scenes/Art/*` byte-identical); ไม่ได้รันฉาก/prefab builder เดิม
- **Rulings ระหว่างทาง:** (1) test filter ของ unity CLI ใช้ได้ทีละชื่อ ไม่รองรับ `A|B`; (2) `CraftingHostTests.Host_Craft_DeductsPartsRice...` input เดิม 10 gel+2 shell+2 shard = 9.6 kg เกิน capacity เมื่อบวก potion 0.5 → แก้เทสต์เป็น 8 gel + คำนวณน้ำหนักใหม่ (8.1/6.8/5.3/4.3); (3) `ItemSkillsHostTests.Host_RingPulse...` ต้อง `ServerAddSeeds(1)` ก่อนหว่าน (farm autoSupply=false); (4) `CraftedGear_CannotBeBoughtFromShops` ต้อง `ServerSetInDungeon(true)` ก่อนทดสอบฝั่งเงินพิเศษ
- **ผลการ final review (fresh-context subagent, opus) + fixes (RED→GREEN ทุกข้อ):**
  - **Critical — `DungeonManager.UpdateServer` recovery branch ปลุก run ใหม่หลัง Ending:** เมื่อ `LobbyManager.HandleDungeonEnding` เรียก `ServerEndRun()` แล้ว cycle ยังเป็น Night (แค่ paused) และ economy ไม่ GameOver → เฟรมถัดไป recovery เด้ง `ServerStartRun` ทำให้ฉาก Ending มี run ชั้น 1 ทำงานอยู่ข้างหลัง และ Return to Lobby ก็ไม่จบ run → แก้ recovery ให้เช็ค `!_cycle.IsPaused` (เทสต์ `EndingHostTests.Host_Ending_WithLobby...` เพิ่ม assert `IsFalse(_dungeon.IsActive)`/`IsFalse(_economy.InDungeon)` หลังรอ 0.45 วิ และหลัง ReturnToLobby)
  - **Important — ซื้อไอเทมคราฟต์ได้ฟรีผ่าน `RequestBuy`:** charms ราคา 0 อยู่ใน `ItemDatabase` ทำให้ `ServerBuy(ShopOfferKind.Gear, "slime_gel_charm")` ผ่าน → แก้ `PlayerInventory.ServerBuyCore` ให้ปฏิเสธ Gear ที่ `Price <= 0` ด้วย `ItemActionResult.InvalidOffer` (ทั้งร้านปกติและ NPC ดันเจี้ยน) + เทสต์ `CraftedGear_CannotBeBoughtFromShops` (starter gear ยังซื้อได้)
  - **Minor (แก้ด้วย):** (a) ปิดแผงด้วย Esc แล้ว `FirstPersonController` อาจอ่าน Esc ซ้ำในเฟรมเดียวกันแล้วปลด cursor → `CraftingStationController.ClosePanel` เลื่อนคืน input FPC ไปเฟรมถัดไป (`RestoreFpcIfDue`); (b) แผง WORKBENCH ค้างเมื่อผู้เล่นถูก teleport ออกไป (กลางคืนลงดัน/กลับ lobby) → ปิดอัตโนมัติเมื่อผู้เล่นอยู่ห่างจากโต๊ะเกิน `InteractRange + 0.5` ม. + เทสต์ `Panel_ClosesWhenPlayerIsTeleportedAway_AndRestoresInput`; (c) เพิ่ม reset `_ending`/`_endingHolderNumber` ใน `LobbyManager.OnNetworkDespawn`
- **สิ่งที่ยังไม่ได้ทำโดย executor:** ตรวจรับมือ 2 อินสแตนซ์ (Task 5 Step 4) — ยังไม่มีการวาง `CraftingTable.prefab` ใน `Coop_Test.unity` (ผู้ใช้วางเองตาม Placement Checklist) และยังไม่ได้ rebuild Windows player ใน `Builds/Windows`; ควร rebuild player หลังผู้ใช้วางโต๊ะแล้วจึงทดสอบ 2 อินสแตนซ์
