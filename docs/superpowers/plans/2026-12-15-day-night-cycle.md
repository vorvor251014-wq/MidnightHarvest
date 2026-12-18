# Day/Night Cycle (Midnight Harvest — Plan 2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** โลกมีรอบวัน/คืนที่ host คุมแต่ผู้เดียว (server-authoritative) — กลางวันนับถอยหลัง 3:30 นาทีจริงแล้วระฆังดังเข้าสู่กลางคืนที่ไม่จับเวลา กลางคืนจบได้ด้วยคำสั่งของ server เท่านั้น (Placeholder hook ให้ Plan 6/7) แล้วขึ้นวันถัดไป (Day 2, 3, …) พร้อม HUD ขั้นต่ำ (วันที่ / เฟส / นาฬิกา) เสียงระฆัง/สัญญาณ และการเปลี่ยนบรรยากาศไฟแบบ placeholder ที่ทุกคนในห้องเห็นตรงกัน

**Architecture:** แยกตรรกะเวลา/เฟสเป็นคลาส C# ล้วน (`DayNightClock`) ที่ทดสอบได้โดยไม่ต้องรันเน็ตเวิร์ก แล้วห่อด้วย `DayNightCycle : NetworkBehaviour` ที่ host เท่านั้นเป็นคนเดินนาฬิกาและเขียน `NetworkVariable` 3 ตัว (`DayNumber`, `Phase`, `PhaseRemaining`) ให้ client ทุกคนอ่าน — client ไม่มีสิทธิ์เขียน/ไม่มี RPC สั่งเปลี่ยนเวลา ฝั่ง client ใช้ `DayNightReplica` (คลาส C# ล้วน) รับ snapshot ครั้งแรกโดยไม่ยิง event ใด ๆ (คนที่ join กลางคืนจึงไม่โดนระฆังซ้ำ) แล้วทำนายเวลาที่เหลือในเครื่องตัวเองระหว่างรอ sync ทุก 0.25 วิ `DayNightBootstrap` (อยู่บน `NetworkManager` ในฉาก `Coop_Test`) จะ spawn prefab `DayNightCycle` ตอน `OnServerStarted` และผูก presenter ทุกตัว (`DayNightHud`, `DayNightBell`, `DayNightAtmosphere`) ทั้งฝั่ง host และ client เมื่อ NetworkObject ปรากฏ การเปลี่ยนเฟสถูกประกาศผ่าน C# event `PhaseChanged(DayNightChange)` ให้ระบบถัดไป (นา/ภาษี/ดันเจี้ยน) ต่อยอด

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่**

**Spec:** `docs/superpowers/specs/2026-12-14-chromademo-design-v2.md` (GDD ฉบับล่าสุด — §4 จังหวะเวลา, §5.2 วัน/คืน และการตาย, §5.7 โทนภาพ, §5.8 ทำคล่าว ๆ ก่อน)

**ขอบเขตแผนนี้ (Plan 2 เท่านั้น):** state machine ของวัน/คืน + ตัวจับเวลากลางวัน + การซิงก์แบบ server-authoritative ผ่าน NGO + HUD ขั้นต่ำ + เสียงระฆัง/สัญญาณ (สร้างเสียงเอง) + transition ด้านแสง/บรรยากาศแบบ placeholder + hook ให้ระบบอื่น
**ไม่อยู่ในแผนนี้:** ดันเจี้ยน/ทางออก/กฎ "ออกครบทุกคนแล้วจบวัน" (Plan 6/7 — แผนนี้แค่เปิด `ServerEndNight()`), งานนา (Plan 3), ภาษี/เศรษฐกิจ (Plan 4), ไอเทม/มานา (Plan 5), มอน/ต่อสู้/ตาย-ชุบ/ไวป์ (Plan 7), คราฟต์/สกิล (Plan 8), เซฟ/โหลด (Plan 9), HUD/เมนูเต็มรูปแบบ/ศิลป์/เสียงจริง (Plan 10)

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- **ห้ามเพิ่ม package** และห้ามแก้ `Packages/manifest.json`; ใช้ NGO 2.14.0 + Unity Transport 2.6.0 + Input System 1.20.1 + uGUI 2.0.0 + Test Framework 1.6.0 ที่มีอยู่แล้ว; ไม่ต้องแก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests` มี `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `UnityEngine.UI`, `Unity.InputSystem` อยู่แล้ว — ไลบรารีเสียงอยู่ใน `UnityEngine.AudioModule` ซึ่ง engine อ้างอิงให้อัตโนมัติ)
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรง IP:port พอร์ตดีฟอลต์ **7777**; ไม่มี dedicated server 24/7, ไม่มี Relay/Lobby
- **Server-authoritative (host-authoritative) เด็ดขาด:** มีแค่ host ที่เดินนาฬิกา (`DayNightClock`) และเขียน `NetworkVariable` (ทุกตัวเป็น `NetworkVariableWritePermission.Server`); client อ่านอย่างเดียว ไม่มี ClientRpc ที่ให้ client สั่งเปลี่ยนเฟส/เวลา และไม่มีปุ่ม/คีย์ลัดฝั่งผู้เล่นให้ข้ามวันหรือข้ามคืน
- **เวลากลางวันดีฟอลต์ = 210 วินาทีจริง (3:30 นาที)** อยู่ในช่วง ~3–4 นาทีตาม GDD §4/§5.2; ปรับได้ที่ค่า `dayDurationSeconds` บน prefab และผ่าน API ฝั่ง server `ServerConfigureDayDuration(float)` (clamp ช่วง `[MinDayDurationSeconds, MaxDayDurationSeconds]` = `[0.1, 3600]`)
- **กลางคืนไม่จับเวลาเด็ดขาด** — ค่าส่งของเวลาที่เหลือตอนกลางคืนคือ sentinel `DayNightClock.Untimed = -1f`; กลางคืนจบได้ทางเดียวคือ server เรียก `DayNightCycle.ServerEndNight()` (Plan 6/7 จะเรียกเมื่อผู้เล่นออก/ตายครบ) ระหว่างที่ยังไม่มีดันเจี้ยน ให้ใช้ Inspector ContextMenu `DEV: End Night (placeholder)` บน `DayNightCycle` ฝั่ง host เท่านั้นสำหรับทดสอบด้วยมือ (ไม่ปรากฏใน HUD/คีย์เกม/บิลด์)
- **เริ่มนับ Day 1 เมื่อ host เริ่มเซสชัน** (cycle ถูก spawn ตอน `NetworkManager.OnServerStarted`); หยุด host = จบ cycle (ไม่มีเซฟ/โหลดในแผนนี้ — Plan 9)
- **greybox ล้วน:** ไม่มี asset/โมเดล/เสียงซื้อหรือดาวน์โหลดเพิ่ม; เสียงระฆังสร้างจากโค้ด (`AudioClip.Create`) และ эффекต์แสงใช้ `RenderSettings` (ambient/fog) + ไฟ 3 ดวงที่มีอยู่แล้วในฉาก
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; ไฟล์ build อยู่ใน `Assets/Scripts/DayNight/`
- **ห้ามแก้ `Assets/Scripts/Player/FirstPersonController.cs`, `Assets/Scenes/Phase1_Test.unity`, `Assets/Editor/Phase1TestSceneBuilder.cs` และไฟล์เทสต์เดิมทุกไฟล์ใน `Assets/Tests/PlayMode/`** — เทสต์เดิมทั้งหมดต้องผ่านเหมือนเดิม; `Coop_Test.unity` สร้างใหม่ได้ผ่าน builder เท่านั้น (ห้ามแก้มือ)
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-daynight/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- รัน PlayMode tests: Unity Editor ที่เปิดโปรเจกต์อยู่ → **Window > General > Test Runner > แท็บ PlayMode > Run All** (ห้ามเปิด batchmode ซ้อนขณะ Editor เปิดโปรเจกต์อยู่) หรือใช้ MCP `custom_unity` ถ้าเชื่อมต่อได้; รัน editor builder ผ่านเมนู `ChromaDemo/...`
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — เทสต์เดิมทุกตัว + 33 test methods ใหม่ (ดูรายการในแต่ละ task)
- UI ใช้ legacy uGUI (`Text`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; HUD ไม่มีปุ่ม/InputField จึงไม่ต้องสร้าง EventSystem เพิ่ม (ใช้ของ `ConnectionMenu` ที่มีอยู่)
- ทุกชื่อคลาส/เมธอด/ค่า/ชื่อ GameObject/ข้อความ ที่ระบุในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- ใช้ `Time.deltaTime` สำหรับการเดินเวลา (เกมหยุดเมื่อ `timeScale = 0`) ไม่ใช้ `unscaledDeltaTime` ในโค้ด production

## Review Focus

1. **client join กลางคืน / sync ครั้งแรกหลัง spawn** — ต้องแสดง Day N / NIGHT / `--:--` ทันที และ**ต้องไม่ดังระฆัง/ไม่ยิง `PhaseChanged`** (ระฆังดังเฉพาะการเปลี่ยนเฟสจริง) → `DayNightReplicaTests.Adopt_NightSnapshot_ShowsNightWithNoChange`, `Apply_WithoutAdopt_InitializesWithoutChange` (Task 1) + `DayNightSceneTests.Host_InCoopScene_SpawnsCycle_BindsPresenters_AndCleansUpOnLeave` (assert `bell.PlayCount == 0` หลัง bind, Task 6)
2. **สั่งข้ามคืน/ข้ามวันไม่ได้** — เรียก `EndNight()` ตอนยังกลางวัน, เรียกซ้ำสองครั้ง, เรียกตอนยังไม่ spawn หรือจาก client ต้องไม่เปลี่ยนสถานะและคืน `false`; ไม่มี UI/คีย์ลัดข้ามคืน → `DayNightClockTests.EndNight_OnlyFromNight_IncrementsDayNumberAndResetsFullDuration` (Task 1), `DayNightCycleHostTests.ServerEndNight_DuringDay_IsRejected_NoSkip` (Task 2)
3. **เฟรมกระตุกหนัก (deltaTime มหาศาล) ตอนหมดเวลากลางวัน** — ต้องเปลี่ยนเป็น Night พอดีหนึ่งครั้ง, เวลาไม่ติดลบ, และกลางคืนไม่หมดเวลาเองซ้ำ → `DayNightClockTests.Tick_HugeDelta_TransitionsOnceAndClampsAtZero`, `Tick_CountsDownDuringDay_NeverGoesNegative_AndExpiresExactlyOnce`, `Tick_IgnoresZeroNegativeAndNonFiniteDelta` (Task 1), `DayNightCycleHostTests.Host_DayExpires_EntersNightOnce_ThenServerEndNightStartsNextDay` (Task 2)
4. **ตั้งเวลากลางวันเพี้ยน** (`0`, ติดลบ, `NaN`, `±Infinity`, เกินเพดาน) — ต้อง clamp เข้าช่วง `[0.1, 3600]` โดย `NaN` → 210 และไม่ทำให้ clock พัง → `DayNightClockTests.SetDayDuration_ClampsInvalidValues_AndRestartsOnlyDuringDay` (Task 1), `DayNightCycleHostTests.ServerConfigureDayDuration_Clamps_AndRestartsTodaysCountdown` (Task 2)
5. **ตัวเลข HUD ตอนขอบเวลา** — เริ่มที่ `03:30`, เศษวินาทีปัดขึ้น, ถึงศูนย์แสดง `00:00` ไม่ติดลบ, กลางคืนแสดง `--:--`, เลขวันเพิ่มเฉพาะตอน Night→Day → `DayNightClockTests.FormatClock_ShowsMinutesSeconds_RoundsUp_AndNeverNegative` (Task 1), `DayNightHudTests.Hud_BoundToHostCycle_ShowsDayThenNightThenNextDay` (Task 5)

## แผนถัดไป (Plan 3–10 — คนละเอกสาร จะเขียนตามหลัง Plan 2)

- Plan 3 — งานนา (แปลง, เมล็ด, รดน้ำ, โตข้ามคืน [ฟัง `DayNightCycle.PhaseChanged` ตอน Night→Day], เก็บ, ปุ๋ย)
- Plan 4 — เศรษฐกิจ + ภาษี (เงินกองกลาง, เงินพิเศษดันเจี้ยน, ขายข้าว/NPC ลึกลับ, ภาษีทุก 3 วัน [ใช้ `DayNumber` / `PhaseChanged`], หนี้/ดอกเบี้ย, แพ้)
- Plan 5 — ไอเทม/มานา/น้ำหนัก/Stamina/กระเป๋า (ScriptableObject data, พาสซีฟ/แอ็กทีฟ)
- Plan 6 — ดันเจี้ยน (ห้อง modular ชั้น 1–4 สุ่ม, ชั้น 5 ทำมือ, ทางออก/NPC ชั้น 1; เรียก `ServerEndNight()` เมื่อผู้เล่นออก/ตายครบทุกคน แทน ContextMenu placeholder)
- Plan 7 — มอน/ต่อสู้/ตาย-ร่าง-ชุบ/ไวป์/เงื่อนไขตอนจบ
- Plan 8 — คราฟต์ที่โต๊ะทำงาน + สกิลไอเทมที่ใช้กับนา/ส่งผลถึงเพื่อน
- Plan 9 — เซฟ/โหลด (host เก็บเซฟ) + ความคืบหน้า/ตอนจบซ่อน (เก็บ/คืน `DayNumber` — แผนนี้มี `DayNightClock.Reset()` เตรียมไว้)
- Plan 10 — HUD/เมนูเต็มรูปแบบ/ขัดเกลาโมเดล low-poly/เสียง/เอฟเฟกต์/สมดุล (แทนที่ `DayNightBell` procedural clip, `DayNightAtmosphere` preset และ HUD ขั้นต่ำ)

---

## File Structure (Plan 2)

**สร้างใหม่ — runtime (`Assets/Scripts/DayNight/`)**
- `DayNightTypes.cs` — `enum DayNightPhase { Day, Night }`, `enum DayNightTransition { None, DayToNight, NightToDay }`, `readonly struct DayNightChange`
- `DayNightClock.cs` — state machine + ตัวจับเวลากลางวัน (C# ล้วน, server ใช้) + ฟังก์ชันจัดข้อความ HUD (static)
- `DayNightReplica.cs` — กระจกสถานะฝั่ง client (C# ล้วน): `Adopt` ตอน join, `Apply` ตรวจการเปลี่ยนเฟสจาก NetworkVariable, `Advance` ทำนายเวลาที่เหลือ
- `DayNightCycle.cs` — `NetworkBehaviour`: เดิน `DayNightClock` ฝั่ง server, เขียน `NetworkVariable` 3 ตัว, ประกาศ `PhaseChanged`, `ServerEndNight()`, `ServerConfigureDayDuration()`, ContextMenu dev hook
- `BellTone.cs` — สร้าง `AudioClip` ระฆัง/เสียงเช้าจากโค้ด (ไม่มี asset เสียง)
- `DayNightBell.cs` — เล่นเสียงเมื่อ `PhaseChanged` จริง (ไม่เล่นตอน bind/join)
- `DayNightAtmosphere.cs` — transition แสง/ambient/fog แบบ placeholder (SnapTo / blend ตามเวลา / คืนค่าเดิม)
- `DayNightHud.cs` — HUD ขั้นต่ำด้วย uGUI: `DayText` (วันที่) / `PhaseText` (DAY/NIGHT) / `TimerText` (mm:ss หรือ `--:--`) มุมขวาบน ซ่อนเมื่อยังไม่ผูก cycle
- `DayNightBootstrap.cs` — อยู่บน `NetworkManager`: spawn prefab ตอน `OnServerStarted`, หา cycle ฝั่ง client, ผูก/ยกเลิกผูก presenter

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `DayNightCyclePrefabBuilder.cs` — สร้าง `Assets/Resources/Network/DayNightCycle.prefab` (NetworkObject + DayNightCycle)

**สร้างใหม่ — generated by builders**
- `Assets/Resources/Network/DayNightCycle.prefab`
- `Assets/Scenes/Coop_Test.unity` (สร้างใหม่จาก `CoopTestSceneBuilder` — เพิ่ม `DayNightHud`, `DayNightBell`, `DayNightAtmosphere`, `DayNightBootstrap` และลงทะเบียน prefab ใน `NetworkManager`)

**แก้ไข**
- `Assets/Editor/NetworkPlayerPrefabBuilder.cs` — เปลี่ยน `RefreshNetworkObjectHash(GameObject)` จาก `private static` เป็น `internal static` เท่านั้น (ไม่แก้ logic) เพื่อให้ builder ใหม่ใช้ซ้ำ
- `Assets/Editor/CoopTestSceneBuilder.cs` — สร้าง/โหลด prefab day/night, `networkManager.AddNetworkPrefab(cyclePrefab)`, สร้าง 3 presenter objects + `DayNightBootstrap` และผูก reference ทั้งหมดผ่าน `SerializedObject`

**Tests (`Assets/Tests/PlayMode/` — ไฟล์ใหม่ทั้งหมด ไม่แตะไฟล์เดิม)**
- Task 1: `DayNightClockTests.cs`, `DayNightReplicaTests.cs`
- Task 2: `DayNightCycleHostTests.cs`
- Task 3: `BellToneTests.cs`, `DayNightBellTests.cs`
- Task 4: `DayNightAtmosphereTests.cs`
- Task 5: `DayNightHudTests.cs`
- Task 6: `DayNightSceneTests.cs`

---

### Task 1: Day/Night core — state machine, ตัวจับเวลา, replica ฝั่ง client (C# ล้วน)

**Files:**
- Create: `Assets/Scripts/DayNight/DayNightTypes.cs`, `Assets/Scripts/DayNight/DayNightClock.cs`, `Assets/Scripts/DayNight/DayNightReplica.cs`
- Test: `Assets/Tests/PlayMode/DayNightClockTests.cs`, `Assets/Tests/PlayMode/DayNightReplicaTests.cs`

**Interfaces:**
- Consumes: ไม่มี
- Produces:
  - `ChromaDemo.DayNightPhase` (enum): `Day = 0`, `Night = 1`
  - `ChromaDemo.DayNightTransition` (enum): `None = 0`, `DayToNight = 1`, `NightToDay = 2`
  - `ChromaDemo.DayNightChange` (`readonly struct`): `public readonly DayNightPhase PreviousPhase; public readonly DayNightPhase NewPhase; public readonly int DayNumber;` + ctor `DayNightChange(DayNightPhase previousPhase, DayNightPhase newPhase, int dayNumber)`
  - `ChromaDemo.DayNightClock` (`sealed class`):
    - `public const float DefaultDayDurationSeconds = 210f;` · `public const float Untimed = -1f;` · `public const float MinDayDurationSeconds = 0.1f;` · `public const float MaxDayDurationSeconds = 3600f;`
    - `public DayNightClock(float dayDurationSeconds = DefaultDayDurationSeconds)`
    - `public float DayDurationSeconds { get; }` · `public int DayNumber { get; }` (เริ่ม 1) · `public DayNightPhase Phase { get; }` (เริ่ม Day) · `public float PhaseRemainingSeconds { get; }` (Day: วินาทีที่เหลือ ≥ 0; Night: `Untimed`) · `public bool IsNight { get; }`
    - `public DayNightTransition Tick(float deltaTime)`
    - `public DayNightTransition EndNight()`
    - `public void SetDayDuration(float seconds)`
    - `public void Reset()`
    - `public static float ClampDuration(float seconds)`
    - `public static string FormatClock(DayNightPhase phase, float secondsRemaining)` · `public static string FormatDayLabel(int dayNumber)` · `public static string FormatPhaseLabel(DayNightPhase phase)`
  - `ChromaDemo.DayNightReplica` (`sealed class`):
    - `public int DayNumber { get; }` (เริ่ม 1) · `public DayNightPhase Phase { get; }` (เริ่ม Day) · `public float PhaseRemainingSeconds { get; }` (เริ่ม `Untimed`) · `public bool HasState { get; }`
    - `public void Adopt(int dayNumber, DayNightPhase phase, float remainingSeconds)`
    - `public DayNightChange? Apply(int dayNumber, DayNightPhase phase, float remainingSeconds)`
    - `public void Advance(float deltaTime)`

- [ ] **Step 1: สำรองโฟลเดอร์ก่อนแก้ (ไม่มี git)**

คัดลอก `Assets/`, `Packages/`, `ProjectSettings/` ไปไว้ที่ `Backups/2026-12-15-pre-daynight/` (root ของโปรเจกต์ นอก `Assets`) — ถ้ามีโฟลเดอร์นี้แล้วให้ข้าม

- [ ] **Step 2: เขียน failing tests**

`Assets/Tests/PlayMode/DayNightClockTests.cs`:

```csharp
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class DayNightClockTests
    {
        [Test]
        public void NewClock_StartsAtDayOneWithDefaultDuration()
        {
            Assert.AreEqual(210f, DayNightClock.DefaultDayDurationSeconds, 0.001f);
            Assert.AreEqual(-1f, DayNightClock.Untimed, 0.001f);
            var clock = new DayNightClock();
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(210f, clock.PhaseRemainingSeconds, 0.001f);
            Assert.AreEqual(210f, clock.DayDurationSeconds, 0.001f);
            Assert.IsFalse(clock.IsNight);
        }

        [Test]
        public void Tick_CountsDownDuringDay_NeverGoesNegative_AndExpiresExactlyOnce()
        {
            var clock = new DayNightClock(10f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(3.5f));
            Assert.AreEqual(6.5f, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);

            Assert.AreEqual(DayNightTransition.DayToNight, clock.Tick(6.5f));
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(1, clock.DayNumber);

            Assert.AreEqual(DayNightTransition.None, clock.Tick(100000f), "Night must never time out or transition twice.");
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(1, clock.DayNumber);
        }

        [Test]
        public void Tick_HugeDelta_TransitionsOnceAndClampsAtZero()
        {
            var clock = new DayNightClock(210f);
            Assert.AreEqual(DayNightTransition.DayToNight, clock.Tick(99999f));
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(1f));
        }

        [Test]
        public void Tick_IgnoresZeroNegativeAndNonFiniteDelta()
        {
            var clock = new DayNightClock(5f);
            Assert.AreEqual(DayNightTransition.None, clock.Tick(0f));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(-3f));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(float.NaN));
            Assert.AreEqual(DayNightTransition.None, clock.Tick(float.PositiveInfinity));
            Assert.AreEqual(5f, clock.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
        }

        [Test]
        public void EndNight_OnlyFromNight_IncrementsDayNumberAndResetsFullDuration()
        {
            var clock = new DayNightClock(4f);
            Assert.AreEqual(DayNightTransition.None, clock.EndNight(), "Cannot end the night while it is still day.");
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);

            clock.Tick(4f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(2, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);

            Assert.AreEqual(DayNightTransition.None, clock.EndNight(), "A second EndNight in the same day must be rejected.");
            Assert.AreEqual(2, clock.DayNumber);

            clock.Tick(2f);
            clock.Tick(2f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            Assert.AreEqual(2, clock.DayNumber);
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(3, clock.DayNumber);
            Assert.AreEqual(4f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void SetDayDuration_ClampsInvalidValues_AndRestartsOnlyDuringDay()
        {
            Assert.AreEqual(0.1f, DayNightClock.MinDayDurationSeconds, 0.0001f);
            Assert.AreEqual(3600f, DayNightClock.MaxDayDurationSeconds, 0.0001f);

            var clock = new DayNightClock(10f);
            clock.SetDayDuration(0f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.PhaseRemainingSeconds, 0.0001f);

            clock.SetDayDuration(-5f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(999999f);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.NaN);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.PositiveInfinity);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(float.NegativeInfinity);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, clock.DayDurationSeconds, 0.0001f);

            clock.SetDayDuration(30f);
            Assert.AreEqual(30f, clock.PhaseRemainingSeconds, 0.0001f);

            clock.Tick(30f);
            Assert.AreEqual(DayNightPhase.Night, clock.Phase);
            clock.SetDayDuration(12f);
            Assert.AreEqual(DayNightClock.Untimed, clock.PhaseRemainingSeconds, 0.0001f, "Night stays untimed.");
            Assert.AreEqual(DayNightTransition.NightToDay, clock.EndNight());
            Assert.AreEqual(12f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void Reset_ReturnsToDayOneWithFullDuration()
        {
            var clock = new DayNightClock(3f);
            clock.Tick(3f);
            clock.EndNight();
            clock.Tick(1f);
            clock.Reset();
            Assert.AreEqual(1, clock.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, clock.Phase);
            Assert.AreEqual(3f, clock.PhaseRemainingSeconds, 0.0001f);
        }

        [Test]
        public void FormatClock_ShowsMinutesSeconds_RoundsUp_AndNeverNegative()
        {
            Assert.AreEqual("03:30", DayNightClock.FormatClock(DayNightPhase.Day, 210f));
            Assert.AreEqual("03:30", DayNightClock.FormatClock(DayNightPhase.Day, 209.01f));
            Assert.AreEqual("00:05", DayNightClock.FormatClock(DayNightPhase.Day, 4.2f));
            Assert.AreEqual("00:01", DayNightClock.FormatClock(DayNightPhase.Day, 0.01f));
            Assert.AreEqual("00:00", DayNightClock.FormatClock(DayNightPhase.Day, 0f));
            Assert.AreEqual("00:00", DayNightClock.FormatClock(DayNightPhase.Day, -3f));
            Assert.AreEqual("--:--", DayNightClock.FormatClock(DayNightPhase.Night, -1f));
            Assert.AreEqual("--:--", DayNightClock.FormatClock(DayNightPhase.Night, 99f));
        }

        [Test]
        public void FormatLabels_ShowDayNumberAndPhaseName()
        {
            Assert.AreEqual("Day 1", DayNightClock.FormatDayLabel(1));
            Assert.AreEqual("Day 12", DayNightClock.FormatDayLabel(12));
            Assert.AreEqual("DAY", DayNightClock.FormatPhaseLabel(DayNightPhase.Day));
            Assert.AreEqual("NIGHT", DayNightClock.FormatPhaseLabel(DayNightPhase.Night));
        }
    }
}
```

`Assets/Tests/PlayMode/DayNightReplicaTests.cs`:

```csharp
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class DayNightReplicaTests
    {
        [Test]
        public void Adopt_NightSnapshot_ShowsNightWithNoChange()
        {
            var replica = new DayNightReplica();
            replica.Adopt(3, DayNightPhase.Night, DayNightClock.Untimed);
            Assert.IsTrue(replica.HasState);
            Assert.AreEqual(3, replica.DayNumber);
            Assert.AreEqual(DayNightPhase.Night, replica.Phase);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(10f);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.0001f);
            Assert.IsNull(replica.Apply(3, DayNightPhase.Night, DayNightClock.Untimed), "Repeated night sync must not raise a transition.");
        }

        [Test]
        public void Apply_ReportsChangeOnlyWhenPhaseChanges_AndResyncsRemaining()
        {
            var replica = new DayNightReplica();
            replica.Adopt(1, DayNightPhase.Day, 210f);
            replica.Advance(1f);
            Assert.AreEqual(209f, replica.PhaseRemainingSeconds, 0.001f);

            Assert.IsNull(replica.Apply(1, DayNightPhase.Day, 100f), "Same-phase sync must not raise a transition.");
            Assert.AreEqual(100f, replica.PhaseRemainingSeconds, 0.001f, "Sync must overwrite predicted remaining.");

            DayNightChange? toNight = replica.Apply(1, DayNightPhase.Night, DayNightClock.Untimed);
            Assert.IsTrue(toNight.HasValue);
            Assert.AreEqual(DayNightPhase.Day, toNight.Value.PreviousPhase);
            Assert.AreEqual(DayNightPhase.Night, toNight.Value.NewPhase);
            Assert.AreEqual(1, toNight.Value.DayNumber);
            Assert.AreEqual(DayNightClock.Untimed, replica.PhaseRemainingSeconds, 0.001f);
            Assert.IsNull(replica.Apply(1, DayNightPhase.Night, DayNightClock.Untimed));

            replica.Advance(5f);
            DayNightChange? toDay = replica.Apply(2, DayNightPhase.Day, 210f);
            Assert.IsTrue(toDay.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toDay.Value.PreviousPhase);
            Assert.AreEqual(DayNightPhase.Day, toDay.Value.NewPhase);
            Assert.AreEqual(2, toDay.Value.DayNumber);
            Assert.AreEqual(2, replica.DayNumber);
            Assert.AreEqual(210f, replica.PhaseRemainingSeconds, 0.001f);
        }

        [Test]
        public void Advance_PredictsDayCountdown_NeverNegative_AndIgnoresInvalidDelta()
        {
            var replica = new DayNightReplica();
            replica.Adopt(1, DayNightPhase.Day, 1f);
            replica.Advance(0.4f);
            Assert.AreEqual(0.6f, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(0f);
            replica.Advance(-2f);
            Assert.AreEqual(0.6f, replica.PhaseRemainingSeconds, 0.0001f);
            replica.Advance(5f);
            Assert.AreEqual(0f, replica.PhaseRemainingSeconds, 0.0001f, "Client prediction clamps at zero; only the server leaves Day.");
            Assert.AreEqual(DayNightPhase.Day, replica.Phase);
        }

        [Test]
        public void Apply_WithoutAdopt_InitializesWithoutChange()
        {
            var replica = new DayNightReplica();
            Assert.IsNull(replica.Apply(2, DayNightPhase.Day, 50f));
            Assert.IsTrue(replica.HasState);
            Assert.AreEqual(2, replica.DayNumber);
            Assert.AreEqual(50f, replica.PhaseRemainingSeconds, 0.0001f);
        }
    }
}
```

- [ ] **Step 3: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'DayNightClock' / 'DayNightReplica' / 'DayNightPhase' could not be found`

- [ ] **Step 4: เขียน `DayNightTypes.cs`, `DayNightClock.cs`, `DayNightReplica.cs`**

`DayNightTypes.cs`: ประกาศ enum/struct ตาม Interfaces (enum ไม่ระบุเลขก็ได้ แต่ระบุ `Day = 0`, `Night = 1`, `None = 0` ตามแผน)

`DayNightClock.cs` — พฤติกรรมแม่นยำ:
- ctor: `_dayDurationSeconds = ClampDuration(dayDurationSeconds);` `DayNumber = 1; Phase = Day; PhaseRemainingSeconds = _dayDurationSeconds;`
- `ClampDuration(seconds)`: `NaN` → `DefaultDayDurationSeconds`; `+Infinity` → `MaxDayDurationSeconds`; `-Infinity` → `MinDayDurationSeconds`; อื่น ๆ → `Mathf.Clamp(seconds, MinDayDurationSeconds, MaxDayDurationSeconds)`
- `Tick(deltaTime)`: ถ้า `Phase != Day` หรือ `!(deltaTime > 0f)` หรือ `float.IsInfinity(deltaTime)` หรือ `float.IsNaN(deltaTime)` คืน `None` (ไม่แตะ state) · ไม่งั้น `PhaseRemainingSeconds = Mathf.Max(0f, PhaseRemainingSeconds - deltaTime);` ถ้า `> 0f` คืน `None` · ไม่งั้นตั้ง `Phase = Night; PhaseRemainingSeconds = Untimed;` คืน `DayToNight` (ไม่แตะ `DayNumber`)
- `EndNight()`: ถ้า `Phase != Night` คืน `None` · ไม่งั้น `DayNumber++; Phase = Day; PhaseRemainingSeconds = _dayDurationSeconds;` คืน `NightToDay`
- `SetDayDuration(seconds)`: `_dayDurationSeconds = ClampDuration(seconds);` ถ้า `Phase == Day` ให้ `PhaseRemainingSeconds = _dayDurationSeconds;` (ถ้า Night ปล่อยเป็น `Untimed`)
- `Reset()`: `DayNumber = 1; Phase = Day; PhaseRemainingSeconds = _dayDurationSeconds;`
- `FormatClock(phase, secondsRemaining)`: ถ้า `phase != Day` คืน `"--:--"` · ไม่งั้นถ้า `float.IsNaN(secondsRemaining)` ถือเป็น `0f`; `int total = Mathf.CeilToInt(Mathf.Max(0f, secondsRemaining));` คืน `string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", total / 60, total % 60)`
- `FormatDayLabel(dayNumber)`: `string.Format(CultureInfo.InvariantCulture, "Day {0}", dayNumber)`
- `FormatPhaseLabel(phase)`: Day → `"DAY"`, Night → `"NIGHT"`

`DayNightReplica.cs` — พฤติกรรมแม่นยำ:
- `Adopt(dayNumber, phase, remainingSeconds)`: `HasState = true; DayNumber = dayNumber; Phase = phase; PhaseRemainingSeconds = phase == Day ? Mathf.Max(0f, remainingSeconds) : DayNightClock.Untimed;` (ไม่คืนค่า/ไม่ raise event — ใช้ตอน initial sync)
- `Apply(dayNumber, phase, remainingSeconds)`: จำ `previousPhase = Phase`, `hadState = HasState`; เรียก `Adopt(...)`; ถ้า `!hadState || previousPhase == phase` คืน `null`; ไม่งั้นคืน `new DayNightChange(previousPhase, phase, dayNumber)` (การ sync เฟสเดิมยังต้องเขียน `PhaseRemainingSeconds` ทับค่าที่ทำนายไว้)
- `Advance(deltaTime)`: ถ้า `!HasState || Phase != Day || !(deltaTime > 0f) || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)` return; ไม่งั้น `PhaseRemainingSeconds = Mathf.Max(0f, PhaseRemainingSeconds - deltaTime);` (ไม่เปลี่ยน Phase เอง — server เท่านั้นที่จบวัน)

- [ ] **Step 5: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `DayNightClockTests` 9 methods, `DayNightReplicaTests` 4 methods + เทสต์เดิมทั้งหมดยังผ่าน

---

### Task 2: `DayNightCycle` (NetworkBehaviour, server-authoritative) + prefab + builder

**Files:**
- Create: `Assets/Scripts/DayNight/DayNightCycle.cs`
- Create: `Assets/Editor/DayNightCyclePrefabBuilder.cs`
- Modify: `Assets/Editor/NetworkPlayerPrefabBuilder.cs` (private → internal `RefreshNetworkObjectHash` เท่านั้น)
- Generated by builder: `Assets/Resources/Network/DayNightCycle.prefab`
- Test: `Assets/Tests/PlayMode/DayNightCycleHostTests.cs`

**Interfaces:**
- Consumes: `DayNightClock`, `DayNightReplica`, `DayNightPhase`, `DayNightChange`, `DayNightTransition` (Task 1), `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(GameObject)` (pattern เดิมของ Plan 1)
- Produces:
  - `ChromaDemo.DayNightCycle : Unity.Netcode.NetworkBehaviour` (`[RequireComponent(typeof(NetworkObject))]`):
    - `public const float SyncIntervalSeconds = 0.25f;`
    - `public event Action<DayNightChange> PhaseChanged;` — ยิงเมื่อ**เฟสเปลี่ยนจริง**เท่านั้น: ฝั่ง server ยิงตอน `Tick` เปลี่ยน Day→Night หรือ `ServerEndNight()` สำเร็จ; ฝั่ง client ยิงตอนค่าที่ sync มาทำให้เฟสต่างจากที่ถืออยู่ (ไม่ยิงตอน `OnNetworkSpawn`/join)
    - `public int DayNumber { get; }` · `public DayNightPhase CurrentPhase { get; }` · `public float PhaseRemainingSeconds { get; }` (Day: เหลือ ≥ 0; Night: `Untimed = -1f`) · `public float DayDurationSeconds { get; }` (ฝั่ง server = ค่าปัจจุบันของ clock; ก่อน spawn/ฝั่ง client = ค่าที่ clamp จาก serialized field)
    - `public bool ServerEndNight()` — server-only: Night → Day ถัดไป (`DayNumber + 1`, เริ่มนับเต็ม `DayDurationSeconds`) คืน `true`; ถ้าไม่ใช่ server / ไม่ได้ spawn / ยังเป็น Day คืน `false` และไม่เปลี่ยนอะไร
    - `public bool ServerConfigureDayDuration(float seconds)` — server-only: ตั้งความยาววัน (clamp ผ่าน `DayNightClock.ClampDuration`); ถ้าอยู่ใน Day จะเริ่มนับวันนี้ใหม่เต็ม duration และ publish ค่าใหม่; ถ้า Night จะเก็บไว้ใช้กับวันถัดไป; guard เหมือน `ServerEndNight()`
  - prefab `Assets/Resources/Network/DayNightCycle.prefab` — root ชื่อ `DayNightCycle`, มี `NetworkObject` + `DayNightCycle`, `dayDurationSeconds = 210f`, `GlobalObjectIdHash != 0`
  - Editor: `ChromaDemo.EditorTools.DayNightCyclePrefabBuilder` — `public const string PrefabPath = "Assets/Resources/Network/DayNightCycle.prefab";` · `public static GameObject Build()` · menu `[MenuItem("ChromaDemo/Day Night/Rebuild DayNightCycle Prefab")]`
  - `ChromaDemo.EditorTools.NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(GameObject)` = `internal static void`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/DayNightCycleHostTests.cs`**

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
    public class DayNightCycleHostTests
    {
        private const ushort TestPort = 47801;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void StartHost(ushort port = TestPort)
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            Assert.IsTrue(_manager.StartHost());
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            DayNightCycle leftover = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftover != null) UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        [Test]
        public void Prefab_HasNetworkObjectAndCycle_WithDefaultDayDuration()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            DayNightCycle cycle = prefab.GetComponent<DayNightCycle>();
            Assert.IsNotNull(cycle);
            Assert.AreEqual(210f, cycle.DayDurationSeconds, 0.001f);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.IsFalse(cycle.ServerEndNight(), "Unspawned cycle must reject ServerEndNight.");
            Assert.IsFalse(cycle.ServerConfigureDayDuration(5f));
        }

        [UnityTest]
        public IEnumerator Host_SpawnsCycle_StartsDayOne_AndTicksDown()
        {
            StartHost();
            yield return null;
            Assert.IsTrue(_cycle.IsSpawned);
            Assert.IsTrue(_cycle.IsServer);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(210f, _cycle.DayDurationSeconds, 0.001f);
            float first = _cycle.PhaseRemainingSeconds;
            Assert.LessOrEqual(first, 210f);
            Assert.Greater(first, 200f);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.Less(_cycle.PhaseRemainingSeconds, first - 0.2f, "Day countdown must advance on the server.");
            Assert.Greater(_cycle.PhaseRemainingSeconds, 200f);
        }

        [UnityTest]
        public IEnumerator Host_DayExpires_EntersNightOnce_ThenServerEndNightStartsNextDay()
        {
            StartHost();
            yield return null;
            var changes = new List<DayNightChange>();
            _cycle.PhaseChanged += changes.Add;

            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightClock.Untimed, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(DayNightPhase.Day, changes[0].PreviousPhase);
            Assert.AreEqual(DayNightPhase.Night, changes[0].NewPhase);
            Assert.AreEqual(1, changes[0].DayNumber);

            yield return WaitSeconds(0.3f);
            Assert.AreEqual(DayNightPhase.Night, _cycle.CurrentPhase, "Night must not time out on its own.");
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(1, changes.Count);

            Assert.IsTrue(_cycle.ServerEndNight());
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(0.4f, _cycle.PhaseRemainingSeconds, 0.05f);
            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(DayNightPhase.Night, changes[1].PreviousPhase);
            Assert.AreEqual(DayNightPhase.Day, changes[1].NewPhase);
            Assert.AreEqual(2, changes[1].DayNumber);
        }

        [UnityTest]
        public IEnumerator ServerEndNight_DuringDay_IsRejected_NoSkip()
        {
            StartHost();
            yield return null;
            int events = 0;
            _cycle.PhaseChanged += _ => events++;
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.IsFalse(_cycle.ServerEndNight(), "Night cannot be started or skipped into from Day.");
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(0, events);
        }

        [UnityTest]
        public IEnumerator ServerConfigureDayDuration_Clamps_AndRestartsTodaysCountdown()
        {
            StartHost();
            yield return null;
            yield return WaitSeconds(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, 210f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(0f));
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MinDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(999999f));
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(DayNightClock.MaxDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(float.NaN));
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.0001f);

            Assert.IsTrue(_cycle.ServerConfigureDayDuration(5f));
            Assert.AreEqual(5f, _cycle.DayDurationSeconds, 0.0001f);
            Assert.AreEqual(5f, _cycle.PhaseRemainingSeconds, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_Shutdown_DespawnsCycle()
        {
            StartHost();
            yield return null;
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
            _manager.Shutdown();
            yield return WaitUntil(() => !_manager.IsListening);
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>(), "Stopping the host must remove the cycle object.");
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'DayNightCycle' could not be found` (ยังไม่มีคลาส/prefab)

- [ ] **Step 3: เขียน `Assets/Scripts/DayNight/DayNightCycle.cs`**

`namespace ChromaDemo`, `[RequireComponent(typeof(NetworkObject))] public sealed class DayNightCycle : NetworkBehaviour` — พฤติกรรมแม่นยำ:
- ฟิลด์ `[SerializeField] private float dayDurationSeconds = DayNightClock.DefaultDayDurationSeconds;`
- NetworkVariables (ประกาศตามลำดับนี้):
  - `_dayNumber = new NetworkVariable<int>(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server)`
  - `_phase = new NetworkVariable<DayNightPhase>(DayNightPhase.Day, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server)`
  - `_remaining = new NetworkVariable<float>(DayNightClock.Untimed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server)`
- ฟิลด์ส่วนตัว: `DayNightClock _clock;`, `readonly DayNightReplica _replica = new DayNightReplica();`, `float _syncTimer;`
- properties:
  - `DayNumber => IsSpawned && IsServer && _clock != null ? _clock.DayNumber : _replica.DayNumber;`
  - `CurrentPhase => IsSpawned && IsServer && _clock != null ? _clock.Phase : _replica.Phase;`
  - `PhaseRemainingSeconds => IsSpawned && IsServer && _clock != null ? _clock.PhaseRemainingSeconds : _replica.PhaseRemainingSeconds;`
  - `DayDurationSeconds => _clock != null ? _clock.DayDurationSeconds : DayNightClock.ClampDuration(dayDurationSeconds);`
- `OnNetworkSpawn()`: ถ้า `IsServer` → `_clock = new DayNightClock(dayDurationSeconds); PublishAll();` ไม่งั้น → `_replica.Adopt(_dayNumber.Value, _phase.Value, _remaining.Value);` (**ไม่ยิง `PhaseChanged` ตอน spawn**)
- `PublishAll()` (server): เขียน `_dayNumber.Value = _clock.DayNumber;` แล้ว `_phase.Value = _clock.Phase;` แล้ว `_remaining.Value = _clock.PhaseRemainingSeconds;` (ลำดับเลขวันก่อนเฟส) และ `_syncTimer = 0f;`
- `Update()`: ถ้า `!IsSpawned` return; ถ้า `IsServer` → `UpdateServer()` ไม่งั้น `UpdateClient()`
- `UpdateServer()`: `float dt = Time.deltaTime;` · `DayNightTransition t = _clock.Tick(dt);` · ถ้า `t == DayToNight` → `PublishAll(); PhaseChanged?.Invoke(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, _clock.DayNumber)); return;` · ไม่งั้น `_syncTimer += dt;` ถ้า `_syncTimer >= SyncIntervalSeconds` → `_syncTimer = 0f;` ถ้า `Mathf.Abs(_remaining.Value - _clock.PhaseRemainingSeconds) > 0.0001f` → `_remaining.Value = _clock.PhaseRemainingSeconds;`
- `UpdateClient()`: `DayNightChange? change = _replica.Apply(_dayNumber.Value, _phase.Value, _remaining.Value);` · `_replica.Advance(Time.deltaTime);` · ถ้า `change.HasValue` → `PhaseChanged?.Invoke(change.Value);`
- `ServerEndNight()`: ถ้า `!IsSpawned || !IsServer || _clock == null` คืน `false`; จำ `previous = _clock.Phase`; ถ้า `_clock.EndNight() != NightToDay` คืน `false`; `PublishAll(); PhaseChanged?.Invoke(new DayNightChange(previous, _clock.Phase, _clock.DayNumber)); return true;`
- `ServerConfigureDayDuration(float seconds)`: ถ้า `!IsSpawned || !IsServer || _clock == null` คืน `false`; `_clock.SetDayDuration(seconds);` ถ้า `_clock.Phase == DayNightPhase.Day` → `_remaining.Value = _clock.PhaseRemainingSeconds; _syncTimer = 0f;` คืน `true`
- ContextMenu (placeholder ของ Plan 6): `[ContextMenu("DEV: End Night (placeholder - Plan 6 replaces)")] private void DevEndNight() { if (Application.isPlaying) ServerEndNight(); }` — ทำงานเฉพาะฝั่ง server (ฝั่ง client `ServerEndNight` คืน false) ไม่มีปุ่ม/keybinding ในเกม
- คอมเมนต์หัวคลาสสั้น ๆ ตามสไตล์ไฟล์เดิม (อธิบายว่า server-authoritative, client อ่าน NetworkVariable อย่างเดียว, night untimed)

- [ ] **Step 4: แก้ `Assets/Editor/NetworkPlayerPrefabBuilder.cs` + เขียน `Assets/Editor/DayNightCyclePrefabBuilder.cs`**

- `NetworkPlayerPrefabBuilder.cs`: เปลี่ยน `private static void RefreshNetworkObjectHash(GameObject prefabAsset)` → `internal static void RefreshNetworkObjectHash(GameObject prefabAsset)` เท่านั้น **ห้ามแก้บรรทัดอื่น**
- `DayNightCyclePrefabBuilder.cs` (`namespace ChromaDemo.EditorTools`, `public static class DayNightCyclePrefabBuilder`):
  - `public const string PrefabPath = "Assets/Resources/Network/DayNightCycle.prefab";`
  - `[MenuItem("ChromaDemo/Day Night/Rebuild DayNightCycle Prefab")] public static void RebuildFromMenu() { Build(); }`
  - `public static GameObject Build()`: `Directory.CreateDirectory("Assets/Resources/Network"); AssetDatabase.Refresh();` → สร้าง `var root = new GameObject("DayNightCycle");` → `root.AddComponent<NetworkObject>();` → `DayNightCycle cycle = root.AddComponent<DayNightCycle>();` → ตั้ง `dayDurationSeconds` เป็น `DayNightClock.DefaultDayDurationSeconds` (210f) ผ่าน `SerializedObject` → `GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); Object.DestroyImmediate(root); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();` → เรียก `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);` → `Debug.Log("[DayNightCyclePrefabBuilder] Built " + PrefabPath);` → คืน `prefab` (โหลดซ้ำจาก `PrefabPath` ถ้าจำเป็น)

- [ ] **Step 5: รัน builder**

Run: Unity Editor เมนู **ChromaDemo > Day Night > Rebuild DayNightCycle Prefab**
Expected: Console แสดง `[DayNightCyclePrefabBuilder] Built Assets/Resources/Network/DayNightCycle.prefab` ไม่มี error; ไฟล์ `Assets/Resources/Network/DayNightCycle.prefab` ถูกสร้าง และไม่มี error hash เป็น 0

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `DayNightCycleHostTests` 6 methods + Task 1 + เทสต์เดิมทั้งหมด

---

### Task 3: เสียงระฆัง/สัญญาณ — `BellTone` (สร้างเสียงจากโค้ด) + `DayNightBell`

**Files:**
- Create: `Assets/Scripts/DayNight/BellTone.cs`, `Assets/Scripts/DayNight/DayNightBell.cs`
- Test: `Assets/Tests/PlayMode/BellToneTests.cs`, `Assets/Tests/PlayMode/DayNightBellTests.cs`

**Interfaces:**
- Consumes: `DayNightCycle`, `DayNightChange`, `DayNightPhase` (Task 1–2)
- Produces:
  - `ChromaDemo.BellTone` (static):
    - `public const int SampleRate = 44100;`
    - `public const float NightBellFrequency = 392f;` · `public const float DawnChimeFrequency = 523.25f;`
    - `public const float NightBellDurationSeconds = 2.0f;` · `public const float DawnChimeDurationSeconds = 1.2f;`
    - `public static AudioClip Create(string name, float baseFrequency, float durationSeconds)`
    - `public static AudioClip CreateNightBell()` · `public static AudioClip CreateDawnChime()`
  - `ChromaDemo.DayNightBell : MonoBehaviour`:
    - `[SerializeField] private AudioSource audioSource;` · `[SerializeField, Range(0f, 1f)] private float volume = 0.8f;`
    - `public int PlayCount { get; private set; }` · `public AudioClip LastClip { get; private set; }`
    - `public void Bind(DayNightCycle cycle)` · `public void Unbind()` · `public void PlayFor(DayNightChange change)`
    - `Awake()`: ถ้า `audioSource == null` → `audioSource = gameObject.AddComponent<AudioSource>()` แล้วตั้ง `playOnAwake = false; loop = false; spatialBlend = 0f;`

- [ ] **Step 1: เขียน failing tests**

`Assets/Tests/PlayMode/BellToneTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class BellToneTests
    {
        [Test]
        public void CreateNightBell_HasExpectedClipShape()
        {
            AudioClip clip = BellTone.CreateNightBell();
            Assert.IsNotNull(clip);
            Assert.AreEqual(1, clip.channels);
            Assert.AreEqual(BellTone.SampleRate, clip.frequency);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, clip.length, 0.01f);
            Assert.Greater(BellTone.NightBellFrequency, BellTone.DawnChimeFrequency, "Night bell is lower-pitched than the dawn chime.");
            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void CreateDawnChime_IsShorterAndHigherThanNightBell()
        {
            AudioClip clip = BellTone.CreateDawnChime();
            Assert.IsNotNull(clip);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, clip.length, 0.01f);
            Assert.Less(clip.length, BellTone.NightBellDurationSeconds);
            Assert.Greater(BellTone.DawnChimeFrequency, BellTone.NightBellFrequency);
            UnityEngine.Object.DestroyImmediate(clip);
        }

        [Test]
        public void GeneratedClip_HasAudibleEnergy_AndDecaysToSilence()
        {
            AudioClip clip = BellTone.Create("TestBell", 440f, 0.5f);
            int sampleCount = Mathf.CeilToInt(0.5f * BellTone.SampleRate);
            Assert.AreEqual(sampleCount, clip.samples);
            var data = new float[sampleCount];
            Assert.IsTrue(clip.GetData(data, 0));
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            Assert.Greater(peak, 0.05f, "Bell must be audible.");
            Assert.Less(peak, 1f, "Bell must not clip.");
            Assert.Less(Mathf.Abs(data[0]), 0.001f, "Attack ramp must start near silence (no click).");
            int tailStart = Mathf.Max(0, data.Length - 200);
            for (int i = tailStart; i < data.Length; i++)
                Assert.Less(Mathf.Abs(data[i]), 0.01f, "Tail must decay to silence.");
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}
```

`Assets/Tests/PlayMode/DayNightBellTests.cs`:

```csharp
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightBellTests
    {
        private GameObject _go;
        private DayNightBell _bell;

        private void CreateBell()
        {
            _go = new GameObject("DayNightBell");
            _go.AddComponent<AudioListener>();
            _bell = _go.AddComponent<DayNightBell>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_go != null) UnityEngine.Object.Destroy(_go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayFor_NightTransition_PlaysAndReusesNightBell()
        {
            CreateBell();
            yield return null;
            Assert.AreEqual(0, _bell.PlayCount);
            _bell.PlayFor(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, 1));
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.IsNotNull(_bell.LastClip);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, _bell.LastClip.length, 0.01f);
            AudioClip first = _bell.LastClip;
            _bell.PlayFor(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, 2));
            Assert.AreEqual(2, _bell.PlayCount);
            Assert.AreSame(first, _bell.LastClip, "Night bell clip must be generated once and reused.");
            Assert.IsNotNull(_go.GetComponent<AudioSource>(), "Bell must create its own AudioSource.");
        }

        [UnityTest]
        public IEnumerator PlayFor_DawnTransition_PlaysDawnChime()
        {
            CreateBell();
            yield return null;
            _bell.PlayFor(new DayNightChange(DayNightPhase.Night, DayNightPhase.Day, 2));
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.IsNotNull(_bell.LastClip);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, _bell.LastClip.length, 0.01f);
        }

        [UnityTest]
        public IEnumerator Unbind_IsSafeWhenNeverBound()
        {
            CreateBell();
            yield return null;
            Assert.DoesNotThrow(() => _bell.Unbind());
            Assert.DoesNotThrow(() => _bell.Bind(null));
            Assert.DoesNotThrow(() => _bell.Unbind());
            Assert.AreEqual(0, _bell.PlayCount);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `BellTone` / `DayNightBell` ยังไม่มี

- [ ] **Step 3: เขียน `BellTone.cs`**

`Create(name, baseFrequency, durationSeconds)` — อัลกอริทึม (ส่งเสียงระฆัง placeholder จากผลบวกของคลื่นไซน์ 4 partial ที่ค่อย ๆ จางลงตามเวลา):
- `int sampleCount = Mathf.Max(1, Mathf.CeilToInt(durationSeconds * SampleRate)); float[] samples = new float[sampleCount];`
- สำหรับ `i = 0..sampleCount-1`: `float t = (float)i / SampleRate;`
  - `float attack = Mathf.Clamp01(t / 0.005f);`
  - `float decay = Mathf.Exp(-4f * t);`
  - `float fadeOut = Mathf.Clamp01((durationSeconds - t) / (durationSeconds * 0.25f));`
  - `float envelope = 0.32f * attack * decay * fadeOut;`
  - `float wave = Mathf.Sin(2f * Mathf.PI * baseFrequency * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 2f * t) + 0.22f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 3.01f * t) + 0.10f * Mathf.Sin(2f * Mathf.PI * baseFrequency * 4.2f * t);`
  - `samples[i] = envelope * wave;`
- `AudioClip clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false); clip.SetData(samples, 0); return clip;`
- `CreateNightBell()` = `Create("NightBell", NightBellFrequency, NightBellDurationSeconds)`; `CreateDawnChime()` = `Create("DawnChime", DawnChimeFrequency, DawnChimeDurationSeconds)`

- [ ] **Step 4: เขียน `DayNightBell.cs`**

- `Bind(cycle)`: ถ้า `_cycle == cycle` return; เรียก `Unbind()`; ถ้า `cycle == null` return; `_cycle = cycle; _cycle.PhaseChanged += HandlePhaseChanged;` (**ไม่เล่นเสียงตอน bind**)
- `Unbind()`: ถ้า `_cycle != null` → `_cycle.PhaseChanged -= HandlePhaseChanged; _cycle = null;`
- `OnDestroy()`: เรียก `Unbind()`
- `HandlePhaseChanged(DayNightChange change)`: เรียก `PlayFor(change)`
- `PlayFor(change)`: ถ้า `change.NewPhase == Night` ใช้ `_nightBell ??= BellTone.CreateNightBell()`; ไม่งั้นใช้ `_dawnChime ??= BellTone.CreateDawnChime()` (cache ต่อ instance สร้างครั้งเดียว) → `audioSource.PlayOneShot(clip, volume); LastClip = clip; PlayCount++;`
- คอมเมนต์ mark `DAYNIGHT-PLACEHOLDER`: เสียง procedural นี้จะถูกแทนด้วย asset เสียงจริงใน Plan 10

- [ ] **Step 5: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `BellToneTests` 3 methods, `DayNightBellTests` 3 methods + ทุกเทสต์ก่อนหน้า

---

### Task 4: `DayNightAtmosphere` — transition แสง/ambient/fog แบบ placeholder

**Files:**
- Create: `Assets/Scripts/DayNight/DayNightAtmosphere.cs`
- Test: `Assets/Tests/PlayMode/DayNightAtmosphereTests.cs`

**Interfaces:**
- Consumes: `DayNightCycle`, `DayNightChange`, `DayNightPhase` (Task 1–2)
- Produces:
  - `ChromaDemo.DayNightAtmosphere : MonoBehaviour`:
    - `public struct AtmosphereState { public Color Ambient; public Color FogColor; public float FogDensity; public float LightIntensityScale; }`
    - `public const float DefaultTransitionSeconds = 2f;`
    - `[SerializeField] private Light[] lights = new Light[0];` · `[SerializeField] private float transitionSeconds = DefaultTransitionSeconds;`
    - `public float TransitionSeconds { get; set; }` (setter clamp `Mathf.Max(0f, value)`, getter/setter อ่าน/เขียน `transitionSeconds`)
    - `public float Blend { get; }` — `1f` = กลางวันเต็มที่, `0f` = กลางคืนเต็มที่ (linear progress)
    - `public AtmosphereState AppliedState { get; private set; }` — ค่าล่าสุดที่ apply ลง RenderSettings
    - `public int ConfiguredLightCount { get; }` (= `lights != null ? lights.Length : 0`)
    - `public static AtmosphereState StateFor(DayNightPhase phase)` — Day: `Ambient=(0.42f, 0.36f, 0.28f)`, `FogColor=(0.32f, 0.27f, 0.20f)`, `FogDensity=0.008f`, `LightIntensityScale=1.25f`; Night: `Ambient=(0.10f, 0.105f, 0.14f)`, `FogColor=(0.015f, 0.017f, 0.025f)`, `FogDensity=0.015f`, `LightIntensityScale=0.65f` (ค่า Night ตรงกับ `Phase1TestSceneBuilder.ConfigureLighting` เดิม)
    - `public static AtmosphereState Lerp(in AtmosphereState from, in AtmosphereState to, float t)` — clamp `t` 0..1 แล้ว lerp ทุกฟิลด์ (Color.Lerp, Mathf.Lerp, Mathf.Lerp, Mathf.Lerp)
    - `public void Configure(Light[] targetLights, float seconds)` — ตั้งเป้าหมายไฟ/ระยะเวลา แล้วจับ baseline ใหม่ (ใช้ในเทสต์; builder ตั้งค่าผ่าน SerializedObject แทน)
    - `public void Bind(DayNightCycle cycle)` · `public void Unbind()`
    - `public void SnapTo(DayNightPhase phase)` — กระโดดไปสถานะนั้นทันที (Blend = 1 สำหรับ Day, 0 สำหรับ Night) + apply
    - `public void SetTarget(DayNightPhase phase)` — เริ่ม blend ไปสถานะนั้นตาม `TransitionSeconds` (ถ้า `TransitionSeconds <= 0` กระโดดทันที)
    - `public void RestoreBaseline()` — คืน RenderSettings (ambientLight, fogColor, fogDensity) และ intensity ของไฟทุกดวงกลับค่าที่จับไว้ตอน `Awake`/`Configure`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/DayNightAtmosphereTests.cs`**

```csharp
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightAtmosphereTests
    {
        private GameObject _go;
        private DayNightAtmosphere _atmosphere;
        private GameObject _lightGoA;
        private GameObject _lightGoB;
        private Color _savedAmbient;
        private Color _savedFogColor;
        private float _savedFogDensity;

        [SetUp]
        public void SetUp()
        {
            _savedAmbient = RenderSettings.ambientLight;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;
            RenderSettings.ambientLight = new Color(0.2f, 0.2f, 0.2f);
            RenderSettings.fogColor = new Color(0.1f, 0.1f, 0.1f);
            RenderSettings.fogDensity = 0.05f;

            _lightGoA = new GameObject("LightA");
            _lightGoB = new GameObject("LightB");
            Light lightA = _lightGoA.AddComponent<Light>();
            Light lightB = _lightGoB.AddComponent<Light>();
            lightA.intensity = 10f;
            lightB.intensity = 4f;

            _go = new GameObject("DayNightAtmosphere");
            _atmosphere = _go.AddComponent<DayNightAtmosphere>();
            _atmosphere.Configure(new[] { lightA, lightB }, 0.2f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_atmosphere != null) _atmosphere.RestoreBaseline();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_lightGoA != null) UnityEngine.Object.Destroy(_lightGoA);
            if (_lightGoB != null) UnityEngine.Object.Destroy(_lightGoB);
            RenderSettings.ambientLight = _savedAmbient;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
            yield return null;
        }

        [Test]
        public void StateFor_ReturnsWarmDayAndDarkNightPresets()
        {
            DayNightAtmosphere.AtmosphereState day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            Assert.AreEqual(new Color(0.42f, 0.36f, 0.28f), day.Ambient);
            Assert.AreEqual(new Color(0.32f, 0.27f, 0.20f), day.FogColor);
            Assert.AreEqual(0.008f, day.FogDensity, 0.0001f);
            Assert.AreEqual(1.25f, day.LightIntensityScale, 0.0001f);

            DayNightAtmosphere.AtmosphereState night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            Assert.AreEqual(new Color(0.10f, 0.105f, 0.14f), night.Ambient);
            Assert.AreEqual(new Color(0.015f, 0.017f, 0.025f), night.FogColor);
            Assert.AreEqual(0.015f, night.FogDensity, 0.0001f);
            Assert.AreEqual(0.65f, night.LightIntensityScale, 0.0001f);
        }

        [Test]
        public void Lerp_BlendsAllFields_AndClamps()
        {
            var night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            var day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            var mid = DayNightAtmosphere.Lerp(night, day, 0.5f);
            Assert.AreEqual((0.10f + 0.42f) * 0.5f, mid.Ambient.r, 0.0001f);
            Assert.AreEqual((0.105f + 0.36f) * 0.5f, mid.Ambient.g, 0.0001f);
            Assert.AreEqual((0.14f + 0.28f) * 0.5f, mid.Ambient.b, 0.0001f);
            Assert.AreEqual((0.015f + 0.32f) * 0.5f, mid.FogColor.r, 0.0001f);
            Assert.AreEqual((0.015f + 0.008f) * 0.5f, mid.FogDensity, 0.0001f);
            Assert.AreEqual((0.65f + 1.25f) * 0.5f, mid.LightIntensityScale, 0.0001f);

            var below = DayNightAtmosphere.Lerp(night, day, -1f);
            Assert.AreEqual(night.FogDensity, below.FogDensity, 0.0001f);
            Assert.AreEqual(night.Ambient.r, below.Ambient.r, 0.0001f);
            var above = DayNightAtmosphere.Lerp(night, day, 2f);
            Assert.AreEqual(day.FogDensity, above.FogDensity, 0.0001f);
            Assert.AreEqual(day.LightIntensityScale, above.LightIntensityScale, 0.0001f);
        }

        [Test]
        public void SnapTo_AppliesAmbientFogAndLightScales()
        {
            Light lightA = _lightGoA.GetComponent<Light>();
            Light lightB = _lightGoB.GetComponent<Light>();

            _atmosphere.SnapTo(DayNightPhase.Day);
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
            DayNightAtmosphere.AtmosphereState day = DayNightAtmosphere.StateFor(DayNightPhase.Day);
            Assert.AreEqual(day.Ambient.r, _atmosphere.AppliedState.Ambient.r, 0.0001f);
            Assert.AreEqual(day.FogDensity, _atmosphere.AppliedState.FogDensity, 0.0001f);
            Assert.AreEqual(day.Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(day.FogDensity, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f * 1.25f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f * 1.25f, lightB.intensity, 0.001f);

            _atmosphere.SnapTo(DayNightPhase.Night);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            DayNightAtmosphere.AtmosphereState night = DayNightAtmosphere.StateFor(DayNightPhase.Night);
            Assert.AreEqual(night.Ambient.r, _atmosphere.AppliedState.Ambient.r, 0.0001f);
            Assert.AreEqual(night.Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(night.FogDensity, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f * 0.65f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f * 0.65f, lightB.intensity, 0.001f);
        }

        [UnityTest]
        public IEnumerator SetTarget_BlendsOverTime_AndRestoreBaselineRestoresScene()
        {
            Light lightA = _lightGoA.GetComponent<Light>();
            _atmosphere.SnapTo(DayNightPhase.Night);
            _atmosphere.SetTarget(DayNightPhase.Day);
            Assert.Less(_atmosphere.Blend, 0.5f, "Transition must not jump instantly when TransitionSeconds > 0.");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_atmosphere.Blend < 1f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
            Assert.AreEqual(10f * 1.25f, lightA.intensity, 0.001f);
            Assert.AreEqual(0.42f, RenderSettings.ambientLight.r, 0.01f);

            _atmosphere.RestoreBaseline();
            Assert.AreEqual(0.2f, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(0.05f, RenderSettings.fogDensity, 0.0001f);
            Assert.AreEqual(10f, lightA.intensity, 0.001f);
            Assert.AreEqual(4f, _lightGoB.GetComponent<Light>().intensity, 0.001f);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `DayNightAtmosphere` ยังไม่มี

- [ ] **Step 3: เขียน `Assets/Scripts/DayNight/DayNightAtmosphere.cs`**

พฤติกรรมแม่นยำ:
- ฟิลด์ส่วนตัว: `_baseIntensities`, `_baseAmbient`, `_baseFogColor`, `_baseFogDensity`, `_hasBaseline`, `_cycle`, `_blend = 1f`, `_targetBlend = 1f`, `_transitioning`
- `Awake()`: `CaptureBaseline();` (ยังไม่ apply อะไร — ฉากร้านค้างที่ค่าฐานจนกว่าจะถูก bind; `_blend` เริ่ม 1f)
- `CaptureBaseline()`: เก็บ `RenderSettings.ambientLight`, `RenderSettings.fogColor`, `RenderSettings.fogDensity`, และ `_baseIntensities[i] = lights[i] != null ? lights[i].intensity : 0f;` แล้ว `_hasBaseline = true;`
- `Configure(targetLights, seconds)`: `Unbind(); RestoreBaseline(); lights = targetLights ?? new Light[0]; TransitionSeconds = seconds; CaptureBaseline();` (ไม่ apply blend จนกว่าจะ `SnapTo`/`Bind`)
- `Bind(cycle)`: ถ้า `_cycle == cycle` return; `Unbind();` ถ้า `cycle == null` return; `_cycle = cycle; _cycle.PhaseChanged += HandlePhaseChanged; SnapTo(cycle.CurrentPhase);` (เข้าเกม/new bind = กระโดดไปสถานะปัจจุบันทันที ไม่ animate)
- `Unbind()`: ถ้า `_cycle != null` → `_cycle.PhaseChanged -= HandlePhaseChanged; _cycle = null; RestoreBaseline();` แล้ว `_transitioning = false;` (ถ้าไม่เคย bind ก็ไม่ต้องทำอะไร)
- `OnDestroy()`: `Unbind();`
- `HandlePhaseChanged(DayNightChange change)`: `SetTarget(change.NewPhase);`
- `SnapTo(phase)`: `_targetBlend = phase == Day ? 1f : 0f; _blend = _targetBlend; _transitioning = false; ApplyBlend(_blend);`
- `SetTarget(phase)`: `_targetBlend = phase == Day ? 1f : 0f;` ถ้า `Mathf.Abs(_targetBlend - _blend) > 0.0001f && TransitionSeconds > 0f` → `_transitioning = true;` ไม่งั้น `_blend = _targetBlend; _transitioning = false; ApplyBlend(_blend);`
- `Update()`: ถ้า `!_transitioning` return; `float dt = Time.deltaTime;` ถ้า `dt <= 0f` return; `float step = TransitionSeconds <= 0f ? 1f : dt / TransitionSeconds; _blend = Mathf.MoveTowards(_blend, _targetBlend, step); ApplyBlend(_blend);` ถ้า `Mathf.Abs(_blend - _targetBlend) <= 0.0001f` → `_blend = _targetBlend; _transitioning = false;`
- `ApplyBlend(blend)`: `float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend)); AtmosphereState state = Lerp(StateFor(Night), StateFor(Day), t); AppliedState = state;` ตั้ง `RenderSettings.ambientLight = state.Ambient; RenderSettings.fogColor = state.FogColor; RenderSettings.fogDensity = state.FogDensity;` และสำหรับไฟทุกดวงที่ไม่ null: `lights[i].intensity = _baseIntensities[i] * state.LightIntensityScale;`
- `RestoreBaseline()`: ถ้า `!_hasBaseline` return; คืน RenderSettings 3 ค่าจาก baseline และคืน intensity ของไฟทุกดวงจาก `_baseIntensities`
- คอมเมนต์ mark `DAYNIGHT-PLACEHOLDER`: preset แสง placeholder; Plan 10 แทนด้วยแสง/สภาพอากาศจริง

- [ ] **Step 4: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `DayNightAtmosphereTests` 4 methods + ทุกเทสต์ก่อนหน้า

---

### Task 5: `DayNightHud` — HUD ขั้นต่ำ (วันที่ / เฟส / นาฬิกา)

**Files:**
- Create: `Assets/Scripts/DayNight/DayNightHud.cs`
- Test: `Assets/Tests/PlayMode/DayNightHudTests.cs`

**Interfaces:**
- Consumes: `DayNightCycle`, `DayNightClock.FormatDayLabel/FormatPhaseLabel/FormatClock` (Task 1–2)
- Produces:
  - `ChromaDemo.DayNightHud : MonoBehaviour`:
    - `public const string CanvasName = "DayNightCanvas";` · `public const string DayTextName = "DayText";` · `public const string PhaseTextName = "PhaseText";` · `public const string TimerTextName = "TimerText";`
    - `public DayNightCycle BoundCycle { get; }`
    - `public void Bind(DayNightCycle cycle)` · `public void Unbind()`
    - UI ที่สร้างใน `Awake()` (ชื่อตายตัว, ลูกของ GameObject `DayNightHud`):
      - `DayNightCanvas` (`Canvas` ScreenSpaceOverlay + `CanvasScaler` + `GraphicRaycaster`) — คุมการแสดงผลด้วย `Canvas.enabled` (GameObject ยัง active ตลอด; เริ่มต้น `enabled = false`)
      - `DayNightCanvas/DayNightPanel` (`Image` สี `(0,0,0,0.55)`, anchor/pivot top-right `(1,1)`, `anchoredPosition (-16,-16)`, `sizeDelta (200,88)`)
      - `.../DayText` (`Text`, fontSize 20, bold, มุมซ้ายบนของ panel (12,-8) size (176,26), alignment MiddleLeft)
      - `.../PhaseText` (`Text`, fontSize 15, (12,-40) size (88,24), alignment MiddleLeft)
      - `.../TimerText` (`Text`, fontSize 22, (100,-36) size (88,30), alignment MiddleRight)
      - ทุก Text: ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`, สีขาว, `raycastTarget = false`, ข้อความเริ่มต้น `""`
    - `Update()`: ถ้า `_cycle == null` return; ถ้า `!_cycle.IsSpawned` → `Unbind(); return;` · `Refresh()`: `_dayText.text = DayNightClock.FormatDayLabel(_cycle.DayNumber); _phaseText.text = DayNightClock.FormatPhaseLabel(_cycle.CurrentPhase); _timerText.text = DayNightClock.FormatClock(_cycle.CurrentPhase, _cycle.PhaseRemainingSeconds);`
    - `Bind(cycle)`: `_cycle = cycle;` ถ้า null → `Unbind(); return;` เปิด `Canvas.enabled = true` แล้ว `Refresh()` ทันที
    - `Unbind()`: `_cycle = null; Canvas.enabled = false;` (ไม่ต้องล้างข้อความ)
    - `OnDestroy()`: `Unbind();`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/DayNightHudTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class DayNightHudTests
    {
        private const ushort TestPort = 47802;
        private GameObject _hudGo;
        private DayNightHud _hud;
        private GameObject _managerGo;
        private NetworkManager _manager;
        private GameObject _cycleGo;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            yield return null;

            Transform canvasTransform = _hudGo.transform.Find("DayNightCanvas");
            Assert.IsNotNull(canvasTransform, "DayNightCanvas must be a child of DayNightHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "HUD must be hidden until bound to an active cycle.");
            const string panel = "DayNightCanvas/DayNightPanel/";
            Assert.IsNotNull(GameObject.Find(panel + "DayText").GetComponent<Text>());
            Assert.IsNotNull(GameObject.Find(panel + "PhaseText").GetComponent<Text>());
            Assert.IsNotNull(GameObject.Find(panel + "TimerText").GetComponent<Text>());
            Assert.AreEqual("", GameObject.Find(panel + "DayText").GetComponent<Text>().text);
            Assert.IsNull(_hud.BoundCycle);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToHostCycle_ShowsDayThenNightThenNextDay()
        {
            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            yield return null;

            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            Assert.IsTrue(_manager.StartHost());
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            DayNightCycle cycle = _cycleGo.GetComponent<DayNightCycle>();
            _hud.Bind(cycle);
            yield return null;

            Canvas canvas = _hudGo.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Text dayText = GameObject.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<Text>();
            Text phaseText = GameObject.Find("DayNightCanvas/DayNightPanel/PhaseText").GetComponent<Text>();
            Text timerText = GameObject.Find("DayNightCanvas/DayNightPanel/TimerText").GetComponent<Text>();

            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(cycle, _hud.BoundCycle);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("03:30", timerText.text);

            cycle.ServerConfigureDayDuration(0.5f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return null;
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("NIGHT", phaseText.text);
            Assert.AreEqual("--:--", timerText.text);

            cycle.ServerConfigureDayDuration(5f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            Assert.AreEqual("Day 2", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("00:05", timerText.text);

            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled);
            Assert.IsNull(_hud.BoundCycle);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `DayNightHud` ยังไม่มี

- [ ] **Step 3: เขียน `Assets/Scripts/DayNight/DayNightHud.cs`**

สร้าง UI ใน `Awake()` ด้วย helper คล้าย `ConnectionMenu` (สร้าง `RectTransform`/`Canvas`/`Text`/`Image` ด้วยโค้ด; helper สร้าง Text ตั้ง `font`, `fontSize`, `color = Color.white`, `raycastTarget = false`) ตามชื่อ/ตำแหน่ง/ขนาดใน Interfaces — หลังสร้างเสร็จตั้ง `_canvas.enabled = false;` (helper top-right: `anchorMin = anchorMax = new Vector2(1f, 1f); pivot = new Vector2(1f, 1f); anchoredPosition = new Vector2(-x, -y); sizeDelta = new Vector2(w, h);` โดย panel ใช้ x=16, y=16, w=200, h=88) และพฤติกรรม `Bind`/`Unbind`/`Update`/`Refresh` ตาม Interfaces (ใช้ `Time.deltaTime` ของ cycle อยู่แล้ว ไม่ต้องเก็บ timer เอง)

- [ ] **Step 4: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `DayNightHudTests` 2 methods + ทุกเทสต์ก่อนหน้า

---

### Task 6: ต่อเข้าฉาก `Coop_Test` (bootstrap + presenters) + ตรวจรับ 2 อินสแตนซ์

**Files:**
- Create: `Assets/Scripts/DayNight/DayNightBootstrap.cs`
- Modify: `Assets/Editor/CoopTestSceneBuilder.cs`
- Generated by builder: `Assets/Scenes/Coop_Test.unity` (สร้างใหม่)
- Test: `Assets/Tests/PlayMode/DayNightSceneTests.cs`

**Interfaces:**
- Consumes: `DayNightCycle` (Task 2), `DayNightBell` (Task 3), `DayNightAtmosphere` (Task 4), `DayNightHud` (Task 5), `DayNightCyclePrefabBuilder.PrefabPath`, `NetworkSession`, `CoopTestSceneBuilder`
- Produces:
  - `ChromaDemo.DayNightBootstrap : MonoBehaviour` (`[RequireComponent(typeof(NetworkManager))]`):
    - `[SerializeField] private NetworkManager networkManager;` · `[SerializeField] private GameObject cyclePrefab;` · `[SerializeField] private DayNightHud hud;` · `[SerializeField] private DayNightBell bell;` · `[SerializeField] private DayNightAtmosphere atmosphere;`
    - `public DayNightCycle ActiveCycle { get; }`
    - `public void Configure(GameObject prefab, DayNightHud hudTarget, DayNightBell bellTarget, DayNightAtmosphere atmosphereTarget)` — ตั้ง field ทั้ง 4 (builder ใช้ `SerializedObject`; เทสต์/โค้ดอื่นใช้เมธอดนี้ได้)
    - `public DayNightCycle SpawnCycle()` — server-only path: ถ้า `_activeCycle != null` คืนตัวเดิม; ถ้า `cyclePrefab == null` คืน `null`; `Instantiate(cyclePrefab)`, ตั้งชื่อ `"DayNightCycle"`, ถ้าไม่มี `NetworkObject` ให้ destroy แล้วคืน `null`, เรียก `networkObject.Spawn(true)`, ผูก presenter ทั้งสาม (`hud.Bind(cycle)`, `bell.Bind(cycle)`, `atmosphere.Bind(cycle)` — ข้ามตัวที่เป็น null), เก็บ `_activeCycle` แล้วคืน cycle
  - ฉาก `Assets/Scenes/Coop_Test.unity` (สร้างใหม่):
    - GameObject root เพิ่ม: `DayNightHud` (`DayNightHud`), `DayNightBell` (`DayNightBell`), `DayNightAtmosphere` (`DayNightAtmosphere`; serialized `lights` = 3 ดวง: `Lighting/Light_CeilingWarm`, `Lighting/Light_AccentCyan`, `Lighting/Light_AccentEmber`; `transitionSeconds` ดีฟอลต์ 2)
    - บน GameObject `NetworkManager`: เพิ่ม `DayNightBootstrap` (นอกจาก `NetworkManager`, `UnityTransport`, `NetworkSession`) และผูก `networkManager` → NetworkManager, `cyclePrefab` → prefab day/night, `hud`/`bell`/`atmosphere` → objects ข้างบน
    - `NetworkManager` ลงทะเบียน prefab เพิ่มทั้ง `NetworkPlayer.prefab` และ `DayNightCycle.prefab` (`networkManager.AddNetworkPrefab(...)`)
    - ของเดิมทั้งหมด (Environment, Lighting, ConnectionMenu, PlayerPrefab, ConnectionApproval, Build Settings `Coop_Test` index 0 + `Phase1_Test`) คงเดิม

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/DayNightSceneTests.cs`**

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
    public class DayNightSceneTests
    {
        private const ushort TestPort = 47811;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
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

        [UnityTest]
        public IEnumerator Scene_HasDayNightWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            DayNightHud hud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            DayNightBell bell = UnityEngine.Object.FindFirstObjectByType<DayNightBell>();
            DayNightAtmosphere atmosphere = UnityEngine.Object.FindFirstObjectByType<DayNightAtmosphere>();
            DayNightBootstrap bootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            Assert.IsNotNull(hud, "DayNightHud missing from Coop_Test.");
            Assert.IsNotNull(bell, "DayNightBell missing from Coop_Test.");
            Assert.IsNotNull(atmosphere, "DayNightAtmosphere missing from Coop_Test.");
            Assert.IsNotNull(bootstrap, "DayNightBootstrap missing from Coop_Test.");
            Assert.IsNotNull(bootstrap.GetComponent<NetworkManager>(), "Bootstrap must sit on the NetworkManager object.");
            Assert.AreEqual(3, atmosphere.ConfiguredLightCount, "Atmosphere must be wired to the three room lights.");

            Canvas canvas = hud.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "HUD must stay hidden before a host starts.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>(), "Cycle must only exist after hosting starts.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsCycle_BindsPresenters_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            Color baselineAmbient = RenderSettings.ambientLight;
            float baselineFogDensity = RenderSettings.fogDensity;
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = UnityEngine.Object.FindFirstObjectByType<NetworkSession>();
            DayNightHud hud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            DayNightBell bell = UnityEngine.Object.FindFirstObjectByType<DayNightBell>();
            DayNightAtmosphere atmosphere = UnityEngine.Object.FindFirstObjectByType<DayNightAtmosphere>();
            DayNightBootstrap bootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            atmosphere.TransitionSeconds = 0.1f;
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => bootstrap.ActiveCycle != null && bootstrap.ActiveCycle.IsSpawned, 5f);
            yield return null;

            DayNightCycle cycle = bootstrap.ActiveCycle;
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Canvas canvas = hud.transform.Find("DayNightCanvas").GetComponent<Canvas>();
            Text dayText = GameObject.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<Text>();
            Text phaseText = GameObject.Find("DayNightCanvas/DayNightPanel/PhaseText").GetComponent<Text>();
            Text timerText = GameObject.Find("DayNightCanvas/DayNightPanel/TimerText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual("03:30", timerText.text);
            Assert.AreEqual(1f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Day).Ambient.r, RenderSettings.ambientLight.r, 0.01f);
            Assert.AreEqual(0, bell.PlayCount, "Binding on join must not ring the bell.");

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return WaitSeconds(0.35f);
            Assert.AreEqual("Day 1", dayText.text);
            Assert.AreEqual("NIGHT", phaseText.text);
            Assert.AreEqual("--:--", timerText.text);
            Assert.AreEqual(1, bell.PlayCount);
            Assert.AreEqual(BellTone.NightBellDurationSeconds, bell.LastClip.length, 0.01f);
            Assert.AreEqual(0f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Night).Ambient.r, RenderSettings.ambientLight.r, 0.01f);

            cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            Assert.AreEqual("Day 2", dayText.text);
            Assert.AreEqual("DAY", phaseText.text);
            Assert.AreEqual(2, bell.PlayCount);
            Assert.AreEqual(BellTone.DawnChimeDurationSeconds, bell.LastClip.length, 0.01f);
            yield return WaitSeconds(0.35f);
            Assert.AreEqual(1f, atmosphere.Blend, 0.0001f);
            Assert.AreEqual(DayNightAtmosphere.StateFor(DayNightPhase.Day).Ambient.r, RenderSettings.ambientLight.r, 0.01f);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "HUD must hide after the host leaves.");
            Assert.IsNull(bootstrap.ActiveCycle);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
            yield return null;
            Assert.AreEqual(baselineAmbient.r, RenderSettings.ambientLight.r, 0.01f, "Atmosphere must restore the original scene lighting after leaving.");
            Assert.AreEqual(baselineFogDensity, RenderSettings.fogDensity, 0.0001f);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `DayNightBootstrap` ยังไม่มี (และฉากยังไม่มี wiring)

- [ ] **Step 3: เขียน `Assets/Scripts/DayNight/DayNightBootstrap.cs`**

พฤติกรรมแม่นยำ:
- `Awake()`: ถ้า `networkManager == null` → `networkManager = GetComponent<NetworkManager>();`
- `OnEnable()`: ถ้า `networkManager == null` → `GetComponent<NetworkManager>()`; ถ้าไม่ null → `networkManager.OnServerStarted += HandleServerStarted;`
- `OnDisable()`: ถ้า `networkManager != null` → `networkManager.OnServerStarted -= HandleServerStarted;` แล้ว `Unbind();`
- `HandleServerStarted()`: `SpawnCycle();`
- `Configure(...)`: ตั้ง `cyclePrefab`, `hud`, `bell`, `atmosphere` ตามพารามิเตอร์
- `SpawnCycle()`: ตาม Interfaces (ตรวจ `_activeCycle != null` → คืนตัวเดิม; `Instantiate` → ตั้งชื่อ `"DayNightCycle"` → `networkObject.Spawn(true)` → `SetActiveCycle(cycle)` → คืน cycle)
- `Update()`: ถ้า `_activeCycle == null || !_activeCycle.IsSpawned` → หา `DayNightCycle found = FindFirstObjectByType<DayNightCycle>();` ถ้า `found != null && found.IsSpawned` → `SetActiveCycle(found); return;` · ไม่งั้นถ้า `_bound` → `Unbind();` (กรณีนี้ครอบคลุมทั้ง client ที่เพิ่งได้รับ NetworkObject และตอน host/client หยุดเซสชันจน cycle ถูก destroy)
- `SetActiveCycle(DayNightCycle cycle)`: `_activeCycle = cycle; _bound = true;` เรียก `Bind` ของ presenter ที่ไม่ null ทั้งสาม
- `Unbind()`: `_activeCycle = null;` ถ้า `!_bound` return; `_bound = false;` เรียก `Unbind()` ของ presenter ที่ไม่ null ทั้งสาม (HUD ซ่อนตัว, Atmosphere คืนค่าแสงเดิม, Bell เลิก subscribe)

- [ ] **Step 4: แก้ `Assets/Editor/CoopTestSceneBuilder.cs`**

เพิ่มใน `Build()` ตามลำดับ (ของเดิมทั้งหมดคงไว้):
1. หลังโหลด/สร้าง `prefab` (NetworkPlayer) → โหลด `cyclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DayNightCyclePrefabBuilder.PrefabPath);` ถ้า null → `cyclePrefab = DayNightCyclePrefabBuilder.Build();`
2. หลังตั้ง `networkManager.NetworkConfig` เดิม → `networkManager.AddNetworkPrefab(cyclePrefab);` (ต่อจาก `AddNetworkPrefab(prefab)` เดิม)
3. หลังสร้าง `ConnectionMenu` → สร้าง 3 objects:
   - `var hudGo = new GameObject("DayNightHud"); DayNightHud hud = hudGo.AddComponent<DayNightHud>();`
   - `var bellGo = new GameObject("DayNightBell"); DayNightBell bell = bellGo.AddComponent<DayNightBell>();`
   - `var atmosphereGo = new GameObject("DayNightAtmosphere"); DayNightAtmosphere atmosphere = atmosphereGo.AddComponent<DayNightAtmosphere>();`
   - หาไฟ: `Light ceiling = GameObject.Find("Lighting/Light_CeilingWarm").GetComponent<Light>();` เช่นเดียวกัน `Light_AccentCyan`, `Light_AccentEmber`; ถ้า null ให้ `Debug.LogError("[CoopTestSceneBuilder] Missing room lights for DayNightAtmosphere.")` (ไม่ throw)
   - ตั้ง `atmosphere` ผ่าน `SerializedObject`: `lights` arraySize 3 ตามลำดับ `[ceiling, cyan, ember]` (`GetArrayElementAtIndex(i).objectReferenceValue`) แล้ว `ApplyModifiedPropertiesWithoutUndo()`
4. เพิ่ม bootstrap บน `networkManagerGo`: `DayNightBootstrap bootstrap = networkManagerGo.AddComponent<DayNightBootstrap>();` แล้วผูกผ่าน `SerializedObject`: `networkManager` → `networkManager`, `cyclePrefab` → `cyclePrefab`, `hud` → `hud`, `bell` → `bell`, `atmosphere` → `atmosphere`; `ApplyModifiedPropertiesWithoutUndo()`
5. คงขั้นบันทึกฉาก/`RegisterSceneInBuildSettings()`/log `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity` เดิม

- [ ] **Step 5: รัน builder**

Run: Unity Editor เมนู **ChromaDemo > Coop > Rebuild Coop_Test Scene**
Expected: Console แสดง `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity` ไม่มี error; เปิดฉาก `Coop_Test` เห็นใน Hierarchy: `Environment`, `Lighting`, `NetworkManager` (มี `DayNightBootstrap`), `ConnectionMenu`, `DayNightHud`, `DayNightBell`, `DayNightAtmosphere` (ไม่มี `DayNightCycle` ในฉาก — จะเกิดตอนกด Host) และ `DayNightAtmosphere.lights` มี 3 ตัว

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: **passed ทั้งหมด 0 failed** — `DayNightSceneTests` 2 methods + ทุกเทสต์ของ Task 1–5 (33 test methods ใหม่) + เทสต์เดิมของ Phase1 และ Plan 1 ทั้งหมด (โดยเฉพาะ `CoopSceneTests` และ `CoopHostPlayModeTests` ต้องผ่านเหมือนเดิม)

- [ ] **Step 7: ตรวจรับด้วยมือ — 2 อินสแตนซ์ (host Editor + client Windows build)**

1. เปิดฉาก `Coop_Test` ใน Editor กด **Play** → คลิก **Host** (พอร์ต 7777) → คาดเห็น HUD มุมขวาบน: `Day 1` / `DAY` / `03:30` แล้วนับถอยหลังทุกวินาที; แสงในห้องสว่างขึ้นเป็นโทนอุ่น (ambient/fog/ไฟเปลี่ยนจากค่าฐานมืด)
2. สร้าง Windows build ใหม่: **File > Build Profiles > Windows > Build** ไปที่ `Builds/Windows/MidnightHarvest.exe` (`Coop_Test` เป็นฉาก index 0; ต้อง rebuild เพราะฉาก/สคริปต์เปลี่ยน)
3. เปิด `MidnightHarvest.exe` (หน้าต่างที่ 2) → Address `127.0.0.1` พอร์ต `7777` → คลิก **Join** → คาดเห็น HUD มุมขวาบนแสดงวัน/เฟสเดียวกับ host และเวลาที่เหลือต่างกันไม่เกิน ~1 วินาที; **ไม่มีเสียงระฆังตอน join**; HUD แสดงเฉพาะเมื่อผูก cycle (ก่อน join ยังไม่เห็น)
4. รอจนหมดเวลา (3:30) — ทั้งสองหน้าต่างต้องเปลี่ยนเป็น `Day 1` / `NIGHT` / `--:--` พร้อมกัน, ได้ยินเสียงระฆังต่ำ (procedural) ทั้งสองฝั่ง, แสงในห้องค่อย ๆ มืดลงเป็นค่า night ภายใน ~2 วินาที; รอต่ออีก 15 วินาที → ต้องยังเป็น `NIGHT` และ `--:--` (ไม่จับเวลา)
5. ที่หน้าต่าง Editor (host เท่านั้น): เลือก object `DayNightCycle` ใน Hierarchy (เกิดตอนรัน) → คลิกขวาที่ component `DayNightCycle` → **DEV: End Night (placeholder - Plan 6 replaces)** → ทั้งสองหน้าต่างต้องเปลี่ยนเป็น `Day 2` / `DAY` / `03:30`, ได้ยินเสียง chime สูงขึ้น (dawn), แสงสว่างขึ้นเป็นโทนวัน; ฝั่ง client กด ContextMenu เดียวกันต้องไม่มีผล (ไม่ใช่ server)
6. กด **Esc** แล้วคลิก **Leave** ที่ host → HUD ทั้งสองฝั่งหายไป, แสงในฉากกลับเป็นค่าฐานเดิม, ไม่มี error ใน Console; คลิก **Host** ใหม่ → เริ่ม `Day 1` / `03:30` ใหม่สะอาด
7. (ถ้าทำได้) ทดสอบ late-join กลางคืน: ให้ host รอจนเป็น NIGHT แล้วจึงให้ client join → client ต้องเห็น `Day 1` / `NIGHT` / `--:--` ทันที และ**ไม่ได้ยินระฆัง**

- [ ] **Step 8: ตรวจว่า Phase1 เดิมไม่เสีย**

Run: เปิดฉาก `Phase1_Test` กด Play 1 ครั้ง (หรือดูผลเทสต์เดิมใน Step 6)
Expected: ตัวละคร FPS เดิมเดิน/วิ่ง/กระโดด/มองได้เหมือนเดิม ไม่มี HUD วัน/คืนหรือ NetworkManager โผล่ในฉาก

- [ ] **Step 9: บันทึกผลลงในรายงาน (ไม่ต้อง commit — ไม่มี git)**

รายงาน: จำนวน test ที่ผ่าน/ล้มเหลว, ผลตรวจ 2 อินสแตนซ์ (รวม late-join กลางคืน), ไฟล์ที่สร้าง/แก้ และบั๊กที่เจอ/แก้ (ถ้ามี)

---

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §4 จังหวะเวลา "กลางวันจับเวลา (~3–4 นาทีจริง), กลางคืนไม่จับเวลา" → `DayNightClock.DefaultDayDurationSeconds = 210f`, `Untimed = -1f` (Task 1); §5.2 "กลางวันหมดเวลา/เสียงระฆังดัง → กลางคืน; กลางคืนไม่จับเวลา ไม่มีตัวเลือกข้ามคืน; ครบทุกคนออก/ตาย → วันถัดไป" → Task 1–2 (`ServerEndNight()` เป็น hook ให้ Plan 6/7, ไม่มี UI ข้ามคืน), Task 3 (เสียงระฆัง/signal), Task 6 (transition placeholder แสง + event ให้ระบบอื่น); §5.7 โทนภาพกลางวันอบอุ่น/กลางคืนมืด → `DayNightAtmosphere` presets (Task 4); §5.8 ทำคล่าว ๆ ก่อน, แยกข้อมูล/ต่อยอดง่าย → เสียง procedural, preset placeholder, interface ชัดเจน; §7 ตัวเลขเวลากลางวัน/UI/เครือข่าย → เลือก 210 วิ, HUD ขั้นต่ำ, server-authoritative ผ่าน NetworkVariable; GDD §6 ของเดิม (FPS controller, Phase1_Test, เทสต์เดิม) → คงไว้ไม่แตะ ตรวจใน Task 6 Step 6/8; ส่วนอื่นทั้งหมดอยู่ใน "แผนถัดไป (Plan 3–10)"
- **Step scan:** ทุก step มีชื่อไฟล์/ชื่อเมธอด/ค่าตัวเลข/ข้อความ/เทสต์โค้ดชัดเจน; ส่วน body ที่เป็นอัลกอริทึม (bell tone, atmosphere states/blend, server/client update loop) อธิบายเป็นข้อ ๆ ไม่ได้เขียนโค้ดทั้งไฟล์; ทุก task มี failing test → implement → pass และข้าม commit ตามข้อจำกัดไม่มี git
- **Type consistency:** `DayNightPhase`, `DayNightTransition`, `DayNightChange`, `DayNightClock`, `DayNightReplica` (Task 1) ถูกใช้ชื่อ/ลายเซ็นเดียวกันใน Task 2–6; `DayNightCycle.PhaseChanged` เป็น `event Action<DayNightChange>` ใช้โดย `DayNightBell`/`DayNightAtmosphere`; `Bind(DayNightCycle)`/`Unbind()` ตรงกันทุก presenter และ `DayNightBootstrap`; ชื่อ UI `DayNightCanvas/DayNightPanel/{DayText,PhaseText,TimerText}` ตรงกันระหว่าง `DayNightHud`, `DayNightHudTests`, `DayNightSceneTests`; `PrefabPath = "Assets/Resources/Network/DayNightCycle.prefab"` ตรงกับ `Resources.Load("Network/DayNightCycle")`; `RefreshNetworkObjectHash` เปลี่ยนเป็น `internal static` แล้วเรียกจาก `DayNightCyclePrefabBuilder` ได้ (อยู่ namespace เดียวกัน `ChromaDemo.EditorTools`)
- **Review Focus:** ทั้ง 5 ข้อมีเทสต์อยู่ใน Task ที่รับผิดชอบตามรายการด้านบนแล้ว (Task 1, 2, 5, 6)
- **Proportion:** แผนยาวใกล้เคียง Plan 1 เพราะมีเทสต์โค้ดประกอบทุกไฟล์; ไม่มี implementation body ของ runtime ทั้งไฟล์; จำนวนไฟล์ runtime 9 ไฟล์ + editor 1 ไฟล์ + แก้ editor 2 ไฟล์
- **ความเสี่ยงที่ผู้ตรวจควรรู้:** (1) การซิงก์ client จริงถูกทดสอบในระดับ unit ด้วย `DayNightReplica` + ตรวจด้วยมือ 2 อินสแตนซ์ใน Task 6 Step 7 (PlayMode test ในโปรเซสเดียวทดสอบได้แค่ฝั่ง host/การผูก presenter — แนวเดียวกับ Plan 1) (2) `DayNightCycle` ถูก spawn แบบ dynamic prefab ตอน `NetworkManager.OnServerStarted` จึงไม่ต้องพึ่ง in-scene NetworkObject post-processor (3) `RenderSettings.ambientLight` ในโปรเจกต์ color space Linear อาจอ่านค่ากลับต่างเล็กน้อย เทสต์จึงเทียบค่า ambient ที่ผสมแล้วด้วย tolerance 0.01 (ส่วนค่าที่แน่นอนตรวจผ่าน `AppliedState` และ intensity ของไฟ) (4) ค่า `ServerConfigureDayDuration` เป็น API ฝั่ง server สำหรับเทสต์/ปรับสมดุลอนาคต ไม่ใช่ UI ผู้เล่น จึงไม่ขัดกฎ "ไม่มีตัวเลือกข้ามคืน" (5) `DevEndNight` ContextMenu เห็นเฉพาะใน Inspector ตอน Play และทำงานเฉพาะฝั่ง server — Plan 6 จะลบ/แทนที่
