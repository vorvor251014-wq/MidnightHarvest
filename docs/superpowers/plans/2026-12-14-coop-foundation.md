# Co-op Foundation (Midnight Harvest — Plan 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** ผู้เล่นสูงสุด 4 คนเปิด host ที่เครื่องหนึ่ง แล้วคนอื่น join ด้วย IP:port เข้ามาในโลกเดียวกัน เห็นตัวละครของกันและกันเดิน/วิ่ง/กระโดด/หันมอง พร้อมแอนิเมชันเดินแบบ primitive บนฉาก greybox

**Architecture:** ใช้ Unity Netcode for GameObjects (NGO) 2.14.0 + Unity Transport แบบ host = server + client ต่อตรงด้วย IP:port (ไม่ใช้ Relay/Lobby/dedicated server) ผู้เล่นทุกคนถูก spawn เป็น `NetworkPlayer` prefab ตัวเดียวกัน การเคลื่อนไหวเป็น **owner-authoritative**: แต่ละเครื่องขยับ `CharacterController` ของตัวเองในเครื่อง แล้วให้ `NetworkTransform` (โหมด Owner) ซิงก์ตำแหน่ง/มุมมองไปให้คนอื่น ตัวละครรีโมต (remote copy) ปิด input/กล้อง/CharacterController ทั้งหมด เหลือแค่ตัว greybox (capsule + แขนขา) ที่แกว่งแขนขาตามค่า `NetworkVariable<float> MoveSpeed` ที่เจ้าของตัวละครส่งมา จำนวนผู้เล่นสูงสุด 4 คนบังคับที่ server ผ่าน Connection Approval งานโลกเกมจริง (เวลา/นา/ไอเทม/มอน ฯลฯ) จะเป็น server-authoritative ในแผนถัด ๆ ไป ซึ่งใช้โครงเดียวกับแผนนี้ได้

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`, ดึง `com.unity.transport` 2.6.0 มาเอง), Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests)

**Spec:** `docs/superpowers/specs/2026-12-14-chromademo-design-v2.md` (GDD ฉบับล่าสุดที่เจ้าของเกมอนุมัติ — ฉบับเก่า `2026-12-14-chromademo-design.md` เป็น v1)

**ขอบเขตแผนนี้ (Plan 1 เท่านั้น):** โครงข่าย co-op + ตัวละครผู้เล่นแบบ networked + ฉากทดสอบ `Coop_Test` + เมนู host/join ขั้นต่ำ
**ไม่อยู่ในแผนนี้:** ระบบวัน/คืน, งานนา, ภาษี/เศรษฐกิจ, ดันเจี้ยน, ไอเทม/มานา/น้ำหนัก/Stamina, มอน/ต่อสู้/ตาย-ชุบ, คราฟต์, เซฟ/โหลด, HUD เต็มรูปแบบ, ศิลป์/เสียงจริง — ดูหัวข้อ "แผนถัดไป" ด้านล่าง

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- เพิ่ม dependency เดียวในแผนนี้: `"com.unity.netcode.gameobjects": "2.14.0"` ใน `Packages/manifest.json` (เป็นเวอร์ชัน 2.x ล่าสุดที่รองรับ Unity 6000.0+; Unity 6000.7+ เท่านั้นจึงใช้ 3.x) ห้ามเพิ่ม package อื่น
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรงด้วย IP:port, พอร์ตดีฟอลต์ **7777**, host ฟังบน `0.0.0.0` เพื่อให้เพื่อนใน LAN ต่อได้; ไม่มี PvP, ไม่มี dedicated server 24/7, ไม่มี Relay/Lobby
- สไตล์ภาพรอบนี้เป็น **greybox/primitives** ล้วน (capsule/กล่อง/ทรงกลม) ไม่มีasset/โมเดล/เสียงซื้อหรือดาวน์โหลดเพิ่ม
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools` ตามไฟล์เดิม; ใช้ asmdef เดิม (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests`; โฟลเดอร์ `Assets/Editor` ใช้ predefined `Assembly-CSharp-Editor`)
- **ห้ามแก้ `Assets/Scripts/Player/FirstPersonController.cs` และห้ามแก้พฤติกรรมของ `Assets/Scenes/Phase1_Test.unity`** — PlayMode tests เดิม 6 ตัวต้องผ่านเหมือนเดิม
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-coop/` (นอกโฟลเดอร์ `Assets`)
- รัน PlayMode tests: Unity Editor ที่เปิดโปรเจกต์อยู่ → **Window > General > Test Runner > แท็บ PlayMode > Run All** (ห้ามเปิด batchmode ซ้อนขณะ Editor เปิดโปรเจกต์อยู่) หรือใช้ MCP `custom_unity` ถ้าเชื่อมต่อได้; รัน editor builder ผ่านเมนู `ChromaDemo/...`
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — 6 tests เดิม + 22 test methods ใหม่ (40 cases ถ้านับ TestCase แยก)
- UI ใช้ legacy uGUI (`Text`, `InputField`, `Button`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` และ event system ใช้ `InputSystemUIInputModule` (โปรเจกต์ตั้ง `activeInputHandler: 1` = Input System ใหม่เท่านั้น)
- ข้อความสถานะ (status) ต้องตรงตามค่าคงที่/เมธอดใน `NetworkSession` เป๊ะ ๆ (tests assert ข้อความตรงตัว)
- ทุก GameObject/พรีแฟบที่ระบุชื่อและค่าในแผนนี้ให้ใช้ค่าตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)

## Review Focus

1. **ผู้เล่นคนที่ 5 พยายามเข้าเกมที่เต็ม 4 คนแล้ว** — server ต้องตอบปฏิเสธพร้อมเหตุผล `"Server is full (4 players max)."` โดยผู้เล่นเดิม 4 คนไม่สะดุด → เทสต์ `ConnectionApprovalPolicyTests.Decide_Rejects_WithFullServerReason` (Task 1)
2. **กรอกพอร์ต/IP ผิดในเมนู** (`"abc"`, `"0"`, `"65536"`, `"-1"`, `"7777.5"`, ช่องว่าง, ช่อง address ว่าง) — ต้องไม่ยิงเน็ตเวิร์กเลย และแสดงข้อความบอกเหตุผล ส่วน `" 8080 "` ต้องผ่าน → เทสต์ `ConnectionSettingsTests` (Task 1)
3. **ผู้เล่นรีโมต spawn ระหว่างที่ host กำลังเล่นอยู่** — ต้องไม่ปลดล็อกเมาส์ของ host, ไม่เปิดกล้อง/AudioListener ซ้อน และไม่แย่ง input → เทสต์ `NetworkPlayerTests.ApplyRemoteSetup_DisablesInputAndCamera_AndDoesNotTouchCursor` (Task 2)
4. **ตัวผู้เล่นเองบังกล้องมุมมองบุคคลที่ 1** — body visual ฝั่งเจ้าของต้องปิด ฝั่งรีโมตต้องเปิด → เทสต์ `NetworkPlayerTests.ApplyLocalSetup_EnablesOwnView_AndPlacesAtSpawn` + `ApplyRemoteSetup_...` (Task 2)
5. **กด Host/Join ซ้ำขณะมีเซสชันอยู่ หรือกด Leave ตอนไม่ได้ต่อ** — ต้องคืน `false` / ไม่ทำอะไร ไม่ crash และ status ไม่ค้าง → เทสต์ `NetworkSessionTests.RejectsInvalidInput_AndIgnoresReentry` (Task 1)

## แผนถัดไป (คนละเอกสาร — จะเขียนตามหลัง Plan 1)

Plan 1 นี้เป็นฐานให้ทุกแผนถัดไป แต่ละหัวข้อด้านล่างจะเป็นไฟล์แยกใน `docs/superpowers/plans/`:

- Plan 2 — Day/Night cycle + นาฬิกา/ตัวจับเวลากลางวัน + เสียงระฆัง/เปลี่ยนเฟส (server-authoritative)
- Plan 3 — งานนา (แปลง, เมล็ด, รดน้ำ, โตข้ามคืน, เก็บ, ปุ๋ย)
- Plan 4 — เศรษฐกิจ + ภาษี (เงินกองกลาง, เงินพิเศษดันเจี้ยน, ขายข้าว/NPC ลึกลับ, ภาษีทุก 3 วัน, หนี้/ดอกเบี้ย, แพ้)
- Plan 5 — ไอเทม/มานา/น้ำหนัก/Stamina/กระเป๋า (ScriptableObject data, พาสซีฟ/แอ็กทีฟ)
- Plan 6 — ดันเจี้ยน (ห้อง modular ชั้น 1–4 สุ่ม, ชั้น 5 ทำมือ, ทางออก/NPC ชั้น 1)
- Plan 7 — มอน/ต่อสู้/ตาย-ร่าง-ชุบ/ไวป์/เงื่อนไขตอนจบ
- Plan 8 — คราฟต์ที่โต๊ะทำงาน + สกิลไอเทมที่ใช้กับนา/ส่งผลถึงเพื่อน
- Plan 9 — เซฟ/โหลด (host เก็บเซฟ) + ความคืบหน้า/ตอนจบซ่อน
- Plan 10 — HUD/เมนูเต็มรูปแบบ/ขัดเกลาโมเดล low-poly/เสียง/เอฟเฟกต์/สมดุล

---

## File Structure (Plan 1)

**สร้างใหม่**
- `Assets/Scripts/Network/ConnectionApprovalPolicy.cs` — กติกาวันรับผู้เล่น (สูงสุด 4) แยกเป็น static ล้วน ๆ ทดสอบได้โดยไม่ต้องรันเน็ตเวิร์ก
- `Assets/Scripts/Network/ConnectionSettings.cs` — parse/validate พอร์ตและ address (static ล้วน ๆ)
- `Assets/Scripts/Network/NetworkSession.cs` — คุมการเริ่ม/หยุด host-client บน `NetworkManager` + `UnityTransport` และประกาศสถานะ
- `Assets/Scripts/Network/PlayerSlots.cs` — จุดเกิด 4 จุด, ทิศหัน, การแมป clientId → slot
- `Assets/Scripts/Network/NetworkPlayer.cs` — `NetworkBehaviour` ของผู้เล่น: ตั้งค่า owner/remote, ส่ง `MoveSpeed`, ขับแอนิเมชันรีโมต
- `Assets/Scripts/Network/PlayerBodyAnimator.cs` — แอนิเมชันเดินแบบ primitive (แกว่งแขน/ขา)
- `Assets/Scripts/Network/ConnectionMenu.cs` — เมนู host/join ขั้นต่ำสร้างด้วยโค้ด (uGUI)
- `Assets/Editor/NetworkPlayerPrefabBuilder.cs` — สร้าง `Assets/Resources/Network/NetworkPlayer.prefab`
- `Assets/Editor/CoopTestSceneBuilder.cs` — สร้าง `Assets/Scenes/Coop_Test.unity` (ใช้ห้อง greybox เดิม + NetworkManager + ConnectionMenu)
- `Assets/Resources/Network/NetworkPlayer.prefab` (generated), `Assets/Materials/Network/M_PlayerBody.mat` (generated), `Assets/Scenes/Coop_Test.unity` (generated)
- Tests: `Assets/Tests/PlayMode/ConnectionApprovalPolicyTests.cs`, `ConnectionSettingsTests.cs`, `NetworkSessionTests.cs`, `PlayerSlotsTests.cs`, `PlayerBodyAnimatorTests.cs`, `NetworkPlayerTests.cs`, `CoopSceneTests.cs`, `CoopHostPlayModeTests.cs`

**แก้ไข**
- `Packages/manifest.json` — เพิ่ม `com.unity.netcode.gameobjects: 2.14.0`
- `Assets/Scripts/ChromaDemo.Runtime.asmdef` — เพิ่ม reference `Unity.Netcode.Runtime`, `UnityEngine.UI`
- `Assets/Tests/PlayMode/ChromaDemo.PlayModeTests.asmdef` — เพิ่ม reference `Unity.Netcode.Runtime`, `UnityEngine.UI`
- `Assets/Editor/Phase1TestSceneBuilder.cs` — เปลี่ยน `MaterialSet`, `CreateMaterials`, `ConfigureLighting`, `BuildEnvironment`, `BuildLights` จาก `private` เป็น `internal` เท่านั้น (ไม่แก้ logic)

---

### Task 1: Session core — ติดตั้ง NGO, host/join/leave, กติกา 4 ผู้เล่น

**Files:**
- Modify: `Packages/manifest.json`
- Modify: `Assets/Scripts/ChromaDemo.Runtime.asmdef`, `Assets/Tests/PlayMode/ChromaDemo.PlayModeTests.asmdef`
- Create: `Assets/Scripts/Network/ConnectionApprovalPolicy.cs`, `Assets/Scripts/Network/ConnectionSettings.cs`, `Assets/Scripts/Network/NetworkSession.cs`
- Test: `Assets/Tests/PlayMode/ConnectionApprovalPolicyTests.cs`, `Assets/Tests/PlayMode/ConnectionSettingsTests.cs`, `Assets/Tests/PlayMode/NetworkSessionTests.cs`

**Interfaces:**
- Consumes: ไม่มี (task แรก)
- Produces:
  - `ChromaDemo.ConnectionApprovalPolicy` (static): `public const int MaxPlayers = 4;` · `public static void Decide(int connectedClientCount, Unity.Netcode.NetworkManager.ConnectionApprovalResponse response)` — ถ้า `connectedClientCount < MaxPlayers` → `Approved = true; CreatePlayerObject = true;` ไม่งั้น → `Approved = false; Reason = "Server is full (4 players max).";`
  - `ChromaDemo.ConnectionSettings` (static): `public const string DefaultAddress = "127.0.0.1";` · `public const ushort DefaultPort = 7777;` · `public static bool TryParsePort(string text, out ushort port)` (trim; รับเฉพาะเลขจำนวนเต็ม 1–65535; ล้มเหลวคืน `port = 0`) · `public static bool TryNormalizeAddress(string text, out string address)` (trim; null/ว่างคืน false และ `address = ""`)
  - `ChromaDemo.NetworkSession` : `MonoBehaviour` (`[RequireComponent(typeof(NetworkManager))]`, `[RequireComponent(typeof(UnityTransport))]` ใน namespace `Unity.Netcode.Transports.UTP`):
    - `public const ushort DefaultPort = 7777;`
    - `public const string DisconnectedStatus = "Disconnected";`
    - `public const string InvalidPortStatus = "Invalid port. Use a number from 1 to 65535.";`
    - `public const string EmptyAddressStatus = "Enter the host's IP address.";`
    - `public static string HostingStatus(ushort port, int playerCount)` → `$"Hosting on port {port} (players {playerCount}/{ConnectionApprovalPolicy.MaxPlayers})"`
    - `public bool IsActive { get; }` (= `_manager != null && _manager.IsListening`)
    - `public string Status { get; private set; }` (เริ่มต้น `DisconnectedStatus`)
    - `public event Action<string> StatusChanged;`
    - `public bool StartHost(ushort port)` · `public bool StartClient(string address, ushort port)` · `public void Leave()`
  - asmdef references ที่เพิ่ม: runtime และ tests มี `Unity.Netcode.Runtime`, `UnityEngine.UI`

- [ ] **Step 1: สำรองโฟลเดอร์ก่อนแก้ (ไม่มี git)**

คัดลอก `Assets/`, `Packages/`, `ProjectSettings/` ไปไว้ที่ `Backups/2026-12-15-pre-coop/` (root ของโปรเจกต์ นอก `Assets`) — ถ้ามีโฟลเดอร์นี้แล้วให้ข้าม

- [ ] **Step 2: เขียน failing tests (ยังไม่ลง package — คาดว่า compile error เพราะไม่มี namespace `Unity.Netcode`)**

`Assets/Tests/PlayMode/ConnectionApprovalPolicyTests.cs`:

```csharp
using NUnit.Framework;
using Unity.Netcode;

namespace ChromaDemo.Tests
{
    public class ConnectionApprovalPolicyTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Decide_Approves_WhenFewerThanFourConnected(int connected)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            ConnectionApprovalPolicy.Decide(connected, response);
            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject);
        }

        [TestCase(4)]
        [TestCase(5)]
        public void Decide_Rejects_WithFullServerReason(int connected)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            ConnectionApprovalPolicy.Decide(connected, response);
            Assert.IsFalse(response.Approved);
            Assert.AreEqual("Server is full (4 players max).", response.Reason);
        }

        [Test]
        public void MaxPlayers_IsFour()
        {
            Assert.AreEqual(4, ConnectionApprovalPolicy.MaxPlayers);
        }
    }
}
```

`Assets/Tests/PlayMode/ConnectionSettingsTests.cs`:

```csharp
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class ConnectionSettingsTests
    {
        [TestCase("7777", 7777)]
        [TestCase(" 8080 ", 8080)]
        [TestCase("1", 1)]
        [TestCase("65535", 65535)]
        public void TryParsePort_AcceptsValidPorts(string text, ushort expected)
        {
            Assert.IsTrue(ConnectionSettings.TryParsePort(text, out ushort port));
            Assert.AreEqual(expected, port);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("-1")]
        [TestCase("abc")]
        [TestCase("7777.5")]
        public void TryParsePort_RejectsInvalidPorts(string text)
        {
            Assert.IsFalse(ConnectionSettings.TryParsePort(text, out ushort port));
            Assert.AreEqual((ushort)0, port);
        }

        [Test]
        public void TryNormalizeAddress_Trims_AndRejectsBlank()
        {
            Assert.IsTrue(ConnectionSettings.TryNormalizeAddress(" 192.168.1.20 ", out string address));
            Assert.AreEqual("192.168.1.20", address);
            Assert.IsFalse(ConnectionSettings.TryNormalizeAddress("   ", out _));
            Assert.IsFalse(ConnectionSettings.TryNormalizeAddress(null, out _));
        }
    }
}
```

`Assets/Tests/PlayMode/NetworkSessionTests.cs`:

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
    public class NetworkSessionTests
    {
        private GameObject _go;
        private NetworkManager _manager;
        private NetworkSession _session;

        private void CreateManager()
        {
            _go = new GameObject("NetworkManager");
            _go.SetActive(false);
            _manager = _go.AddComponent<NetworkManager>();
            _go.AddComponent<UnityTransport>();
            _session = _go.AddComponent<NetworkSession>();
            _go.SetActive(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_session != null && _session.IsActive) _session.Leave();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [UnityTest]
        public IEnumerator StartHost_BeginsHosting_AndReportsPlayerCount()
        {
            CreateManager();
            Assert.IsTrue(_session.StartHost(47771));
            yield return WaitUntil(() => _manager.IsHost && _manager.IsListening && _manager.ConnectedClientsIds.Count == 1
                && _session.Status == NetworkSession.HostingStatus(47771, 1));
            Assert.IsTrue(_session.IsActive);
            Assert.AreEqual(NetworkSession.HostingStatus(47771, 1), _session.Status);
        }

        [UnityTest]
        public IEnumerator Leave_ShutsDown_AndReportsDisconnected()
        {
            CreateManager();
            Assert.IsTrue(_session.StartHost(47772));
            yield return WaitUntil(() => _manager.IsHost && _manager.ConnectedClientsIds.Count == 1);
            _session.Leave();
            yield return WaitUntil(() => !_manager.IsListening && !_session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, _session.Status);
        }

        [UnityTest]
        public IEnumerator RejectsInvalidInput_AndIgnoresReentry()
        {
            CreateManager();
            Assert.IsFalse(_session.StartHost(0));
            Assert.AreEqual(NetworkSession.InvalidPortStatus, _session.Status);
            Assert.IsFalse(_session.StartClient("   ", 47773));
            Assert.AreEqual(NetworkSession.EmptyAddressStatus, _session.Status);

            Assert.IsTrue(_session.StartHost(47773));
            yield return WaitUntil(() => _manager.IsHost && _manager.ConnectedClientsIds.Count == 1
                && _session.Status == NetworkSession.HostingStatus(47773, 1));

            Assert.IsFalse(_session.StartHost(47774), "Starting a second session while active must fail.");
            Assert.IsFalse(_session.StartClient("127.0.0.1", 47774));
            Assert.AreEqual(NetworkSession.HostingStatus(47773, 1), _session.Status);

            _session.Leave();
            yield return WaitUntil(() => !_manager.IsListening);
            _session.Leave(); // no-op when idle
            Assert.AreEqual(NetworkSession.DisconnectedStatus, _session.Status);
        }
    }
}
```

- [ ] **Step 3: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'Netcode' does not exist in the namespace 'Unity'` (และ `ConnectionApprovalPolicy`/`NetworkSession`/`ConnectionSettings` ยังไม่มี)

- [ ] **Step 4: ติดตั้ง package + แก้ asmdef**

- `Packages/manifest.json`: เพิ่ม `"com.unity.netcode.gameobjects": "2.14.0"` ใน `dependencies` (เรียงตามตัวอักษร)
- กลับเข้า Unity Editor ให้ Package Manager resolve จนเสร็จ (ตรวจว่าโฟลเดอร์ `Library/PackageCache/com.unity.netcode.gameobjects@2.14.0` ปรากฏ และ `Packages/packages-lock.json` มี `com.unity.netcode.gameobjects` + `com.unity.transport` 2.6.0)
- `Assets/Scripts/ChromaDemo.Runtime.asmdef`: `references` = `["Unity.InputSystem", "Unity.Netcode.Runtime", "UnityEngine.UI"]`
- `Assets/Tests/PlayMode/ChromaDemo.PlayModeTests.asmdef`: `references` = `["UnityEngine.TestRunner", "UnityEditor.TestRunner", "Unity.InputSystem", "Unity.InputSystem.TestFramework", "ChromaDemo.Runtime", "Unity.Netcode.Runtime", "UnityEngine.UI"]`
- ถ้า Unity ถามให้ restart/ยืนยันการเพิ่ม package ให้ยืนยัน

- [ ] **Step 5: เขียน `Assets/Scripts/Network/ConnectionApprovalPolicy.cs`**

```csharp
using Unity.Netcode;

namespace ChromaDemo
{
    public static class ConnectionApprovalPolicy
    {
        public const int MaxPlayers = 4;
        public const string FullReason = "Server is full (4 players max).";

        public static void Decide(int connectedClientCount, NetworkManager.ConnectionApprovalResponse response)
        {
            if (connectedClientCount < MaxPlayers)
            {
                response.Approved = true;
                response.CreatePlayerObject = true;
                return;
            }
            response.Approved = false;
            response.Reason = FullReason;
        }
    }
}
```

- [ ] **Step 6: เขียน `Assets/Scripts/Network/ConnectionSettings.cs`**

`namespace ChromaDemo`, `public static class ConnectionSettings` — `TryParsePort` ใช้ `ushort.TryParse(text?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out port) && port >= 1` (ล้มเหลวตั้ง `port = 0`) · `TryNormalizeAddress` trim แล้วถ้า `string.IsNullOrEmpty` คืน false (`address = ""`) ไม่งั้นคืน true

- [ ] **Step 7: เขียน `Assets/Scripts/Network/NetworkSession.cs`**

`namespace ChromaDemo`, `sealed class NetworkSession : MonoBehaviour` ตาม Interfaces ด้านบน โดยมีพฤติกรรมแม่นยำดังนี้:
- `Awake()`: `_manager = GetComponent<NetworkManager>(); _transport = GetComponent<UnityTransport>();` · ถ้า `_manager.NetworkConfig == null` → `_manager.NetworkConfig = new NetworkConfig();` · ถ้า `_manager.NetworkConfig.NetworkTransport == null` → ตั้งเป็น `_transport` · subscribe `_manager.OnClientConnectedCallback`, `_manager.OnClientDisconnectCallback`, `_manager.OnTransportFailure`
- `OnDestroy()`: unsubscribe ทั้งหมด
- `StartHost(ushort port)`: ถ้า `IsActive` คืน `false` (ไม่แตะ status) · ถ้า `port == 0` → status `InvalidPortStatus`, คืน `false` · `_transport.SetConnectionData("127.0.0.1", port, "0.0.0.0")` · `_manager.NetworkConfig.ConnectionApproval = true; _manager.ConnectionApprovalCallback = (request, response) => ConnectionApprovalPolicy.Decide(_manager.ConnectedClientsIds.Count, response);` · `_port = port` · ถ้า `_manager.StartHost()` คืน false → status `$"Failed to start host on port {port}."`, คืน `false` · ไม่งั้น `SetStatus(HostingStatus(port, _manager.ConnectedClientsIds.Count))`, คืน `true`
- `StartClient(string address, ushort port)`: ถ้า `IsActive` คืน `false` · ถ้า `!ConnectionSettings.TryNormalizeAddress(address, out string clean)` → status `EmptyAddressStatus`, คืน `false` · ถ้า `port == 0` → status `InvalidPortStatus`, คืน `false` · `_address = clean; _port = port;` · `_transport.SetConnectionData(clean, port)` · `_manager.NetworkConfig.ConnectionApproval = true` · ถ้า `_manager.StartClient()` คืน false → status `"Failed to start client."`, คืน `false` · ไม่งั้น status `$"Connecting to {clean}:{port}..."`, คืน `true`
- `Leave()`: ถ้า `!IsActive` → `SetStatus(DisconnectedStatus); return;` · ตั้ง flag `_leaving = true`, `_manager.Shutdown()`, `_leaving = false`, `SetStatus(DisconnectedStatus)`
- `HandleClientConnected(ulong clientId)` (ถ้า `_leaving` ให้ return): ถ้า `_manager.IsServer` → `SetStatus(HostingStatus(_port, _manager.ConnectedClientsIds.Count))`; ไม่งั้นถ้า `clientId == _manager.LocalClientId` → `SetStatus($"Connected to {_address}:{_port}")`
- `HandleClientDisconnected(ulong clientId)` (ถ้า `_leaving` ให้ return): ถ้า `_manager.IsServer` → ถ้า `_manager.IsListening` ให้ `SetStatus(HostingStatus(_port, _manager.ConnectedClientsIds.Count))`; ไม่งั้น → `SetStatus(DisconnectedStatus)`
- `HandleTransportFailure()` (ถ้า `_leaving` ให้ return): `SetStatus("Connection failed.")`
- `SetStatus(string status)`: `Status = status; StatusChanged?.Invoke(status);`

- [ ] **Step 8: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `ConnectionApprovalPolicyTests` (3 methods / 7 cases), `ConnectionSettingsTests` (3 methods / 13 cases), `NetworkSessionTests` (3 tests) + Phase1 tests เดิม 6 ตัว ยังผ่าน

---

### Task 2: NetworkPlayer prefab — ตัวละครผู้เล่น networked + แอนิเมชันเดิน

**Files:**
- Create: `Assets/Scripts/Network/PlayerSlots.cs`, `Assets/Scripts/Network/PlayerBodyAnimator.cs`, `Assets/Scripts/Network/NetworkPlayer.cs`
- Create: `Assets/Editor/NetworkPlayerPrefabBuilder.cs`
- Generated by builder: `Assets/Resources/Network/NetworkPlayer.prefab`, `Assets/Materials/Network/M_PlayerBody.mat`
- Test: `Assets/Tests/PlayMode/PlayerSlotsTests.cs`, `Assets/Tests/PlayMode/PlayerBodyAnimatorTests.cs`, `Assets/Tests/PlayMode/NetworkPlayerTests.cs`

**Interfaces:**
- Consumes: `ConnectionApprovalPolicy.MaxPlayers` (Task 1), `FirstPersonController` เดิม, `ChromaDemo.EditorTools` (pattern `SerializedObject.FindProperty` แบบ `Phase1TestSceneBuilder.BuildPlayer`)
- Produces:
  - `ChromaDemo.PlayerSlots` (static): `public static int SlotFor(ulong clientId)` (= `(int)(clientId % (ulong)ConnectionApprovalPolicy.MaxPlayers)`) · `public static Vector3 SpawnPosition(int slot)` · `public static Quaternion SpawnRotation(int slot)` (ทั้งคู่ wrap slot แบบ modulo 4 รองรับค่าติดลบ)
  - `ChromaDemo.PlayerBodyAnimator` : `MonoBehaviour`:
    - `public const float SwingDegrees = 35f;` · `public const float FullSwingSpeed = 4f;`
    - `public float Phase { get; private set; }`
    - `public static float Angle(float phase, float speed)` = `Mathf.Sin(phase) * SwingDegrees * Mathf.Clamp01(speed / FullSwingSpeed)`
    - `public static float NextPhase(float phase, float speed, float deltaTime)` = `speed < 0.1f ? 0f : phase + deltaTime * (6f + speed)`
    - `public void Configure(Transform leftLeg, Transform rightLeg, Transform leftArm, Transform rightArm)`
    - `public void Tick(float speed, float deltaTime)` — อัปเดต `Phase = NextPhase(Phase, speed, deltaTime)`; `float a = Angle(Phase, speed);` ตั้ง `localRotation = Quaternion.Euler(±a, 0, 0)` โดย leftLeg = `+a`, rightLeg = `-a`, leftArm = `-a`, rightArm = `+a`
  - `ChromaDemo.NetworkPlayer` : `NetworkBehaviour` (`[RequireComponent(typeof(NetworkObject))]`):
    - `public int Slot { get; private set; }` · `public float MoveSpeed { get; }` (= `_moveSpeed.Value`)
    - `public void ApplyLocalSetup(int slot)` · `public void ApplyRemoteSetup()`
    - `_moveSpeed` = `NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner)`
  - พรีแฟบ `Assets/Resources/Network/NetworkPlayer.prefab` โหลดผ่าน `Resources.Load<GameObject>("Network/NetworkPlayer")` — ลำดับชั้นและชื่อตายตัว:
    - root `NetworkPlayer`: `CharacterController` (height 1.8, radius 0.35, center (0,0.9,0), slopeLimit 45, stepOffset 0.35, skinWidth 0.03, minMoveDistance 0), `NetworkObject`, `NetworkTransform` (`AuthorityMode = NetworkTransform.AuthorityModes.Owner`, `Interpolate = true`), `NetworkPlayer`, `FirstPersonController` (**disabled** บน prefab, `playerCamera` ชี้ไปที่ Camera ลูก)
    - ลูก `Main Camera` (**inactive** บน prefab): localPosition (0,1.62,0), tag `MainCamera`, `Camera` (SolidColor, bg (0.01,0.012,0.02,1), near 0.05, far 120, fov 75, allowHDR false, allowMSAA false), `UniversalAdditionalCameraData` (renderPostProcessing false, antialiasing None), `AudioListener`, ลูก `PlayerLamp` (`Light` point, color (0.85,0.92,1), intensity 1.7, range 9, shadows None, ForcePixel, localPosition (0,0.05,-0.15))
    - ลูก `BodyVisual` (active): `PlayerBodyAnimator` + primitives (ไม่มี collider, material `M_PlayerBody` URP/Lit base (0.9, 0.62, 0.25) smoothness 0.1 metallic 0):
      - `Torso` (Capsule) pos (0,1.15,0) scale (0.6,0.5,0.6) · `Head` (Sphere) pos (0,1.62,0) scale (0.32,0.32,0.32)
      - `Hip_L` (empty) pos (-0.15,0.85,0) → ลูก `Leg_L` (Cube) local pos (0,-0.425,0) scale (0.18,0.85,0.18)
      - `Hip_R` (empty) pos (0.15,0.85,0) → ลูก `Leg_R` (Cube) local pos (0,-0.425,0) scale (0.18,0.85,0.18)
      - `Shoulder_L` (empty) pos (-0.38,1.42,0) → ลูก `Arm_L` (Cube) local pos (0,-0.325,0) scale (0.14,0.65,0.14)
      - `Shoulder_R` (empty) pos (0.38,1.42,0) → ลูก `Arm_R` (Cube) local pos (0,-0.325,0) scale (0.14,0.65,0.14)
      - `PlayerBodyAnimator.Configure(Hip_L, Hip_R, Shoulder_L, Shoulder_R)`
  - Editor: `ChromaDemo.EditorTools.NetworkPlayerPrefabBuilder` — `public const string PrefabPath = "Assets/Resources/Network/NetworkPlayer.prefab";` · `public static GameObject Build()` · menu `[MenuItem("ChromaDemo/Network/Rebuild Network Player Prefab")]`

- [ ] **Step 1: เขียน failing tests**

`Assets/Tests/PlayMode/PlayerSlotsTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class PlayerSlotsTests
    {
        [TestCase(0UL, 0)]
        [TestCase(1UL, 1)]
        [TestCase(3UL, 3)]
        [TestCase(4UL, 0)]
        [TestCase(7UL, 3)]
        public void SlotFor_MapsClientIdIntoFourSlots(ulong clientId, int expected)
        {
            Assert.AreEqual(expected, PlayerSlots.SlotFor(clientId));
        }

        [Test]
        public void SpawnPoints_AreFourDistinctFloorSpots_InsideRoom()
        {
            var seen = new HashSet<Vector3>();
            for (int slot = 0; slot < 4; slot++)
            {
                Vector3 p = PlayerSlots.SpawnPosition(slot);
                Assert.IsTrue(seen.Add(p), "Duplicate spawn position at slot " + slot);
                Assert.Less(Mathf.Abs(p.x), 9f);
                Assert.Less(Mathf.Abs(p.z), 9f);
                Assert.AreEqual(0.05f, p.y, 0.001f);
            }
            Assert.AreEqual(PlayerSlots.SpawnPosition(0), PlayerSlots.SpawnPosition(4), "Slots wrap modulo 4.");
            Assert.AreEqual(PlayerSlots.SpawnPosition(0), PlayerSlots.SpawnPosition(-4), "Negative slots wrap modulo 4.");
        }

        [Test]
        public void SpawnRotation_FacesRoomCentre()
        {
            Assert.AreEqual(90f, PlayerSlots.SpawnRotation(0).eulerAngles.y, 0.01f);
            Assert.AreEqual(270f, PlayerSlots.SpawnRotation(1).eulerAngles.y, 0.01f);
            Assert.AreEqual(0f, PlayerSlots.SpawnRotation(2).eulerAngles.y, 0.01f);
            Assert.AreEqual(180f, PlayerSlots.SpawnRotation(3).eulerAngles.y, 0.01f);
        }
    }
}
```

`Assets/Tests/PlayMode/PlayerBodyAnimatorTests.cs`:

```csharp
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerBodyAnimatorTests
    {
        [Test]
        public void Angle_IsZeroWhenStill_AndFullAtWalkSpeed()
        {
            Assert.AreEqual(0f, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, 0f), 0.001f);
            Assert.AreEqual(PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, PlayerBodyAnimator.FullSwingSpeed), 0.001f);
            Assert.AreEqual(PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, 6.5f), 0.001f, "Sprint must not exceed full swing.");
            Assert.AreEqual(-PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 1.5f, 4f), 0.001f);
            Assert.AreEqual(35f, PlayerBodyAnimator.SwingDegrees, 0.001f);
        }

        [Test]
        public void NextPhase_ResetsWhenStill_AndAdvancesFasterWithSpeed()
        {
            Assert.AreEqual(0f, PlayerBodyAnimator.NextPhase(2f, 0f, 0.1f), 0.0001f);
            Assert.Greater(PlayerBodyAnimator.NextPhase(0.5f, 6.5f, 0.1f), PlayerBodyAnimator.NextPhase(0.5f, 4f, 0.1f));
            Assert.Greater(PlayerBodyAnimator.NextPhase(0.5f, 4f, 0.1f), 0.5f);
        }

        [UnityTest]
        public IEnumerator Tick_SwingsLimbs_AndReturnsToNeutralWhenStill()
        {
            var root = new GameObject("Animator");
            var leftLeg = new GameObject("L").transform;
            var rightLeg = new GameObject("R").transform;
            var leftArm = new GameObject("LA").transform;
            var rightArm = new GameObject("RA").transform;
            leftLeg.SetParent(root.transform, false);
            rightLeg.SetParent(root.transform, false);
            leftArm.SetParent(root.transform, false);
            rightArm.SetParent(root.transform, false);
            var animator = root.AddComponent<PlayerBodyAnimator>();
            animator.Configure(leftLeg, rightLeg, leftArm, rightArm);

            animator.Tick(4f, 0.1f);
            float leg = Mathf.DeltaAngle(0f, leftLeg.localEulerAngles.x);
            Assert.Greater(Mathf.Abs(leg), 0.1f);
            Assert.AreEqual(-leg, Mathf.DeltaAngle(0f, rightLeg.localEulerAngles.x), 0.01f);
            Assert.AreEqual(-leg, Mathf.DeltaAngle(0f, leftArm.localEulerAngles.x), 0.01f);
            Assert.AreEqual(leg, Mathf.DeltaAngle(0f, rightArm.localEulerAngles.x), 0.01f);

            animator.Tick(0f, 0.1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, leftLeg.localEulerAngles.x), 0.01f);
            Object.Destroy(root);
            yield return null;
        }
    }
}
```

`Assets/Tests/PlayMode/NetworkPlayerTests.cs`:

```csharp
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class NetworkPlayerTests
    {
        private GameObject _instance;

        private GameObject CreatePlayer()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(prefab, "Missing Resources/Network/NetworkPlayer.prefab");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_instance != null) Object.Destroy(_instance);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Prefab_HasNetworkComponents_WithOwnerAuthority()
        {
            GameObject p = CreatePlayer();
            Assert.IsNotNull(p.GetComponent<NetworkObject>());
            NetworkTransform nt = p.GetComponent<NetworkTransform>();
            Assert.IsNotNull(nt);
            Assert.AreEqual(NetworkTransform.AuthorityModes.Owner, nt.AuthorityMode);
            Assert.IsTrue(nt.Interpolate);
            CharacterController cc = p.GetComponent<CharacterController>();
            Assert.AreEqual(1.8f, cc.height, 0.001f);
            Assert.AreEqual(0.35f, cc.radius, 0.001f);
            FirstPersonController fpc = p.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc);
            Assert.IsFalse(fpc.enabled, "Controller must start disabled so remote copies never run it.");
            Transform cam = p.transform.Find("Main Camera");
            Assert.IsNotNull(cam);
            Assert.IsFalse(cam.gameObject.activeSelf, "First-person camera must start inactive on the prefab.");
            Assert.IsNotNull(cam.GetComponent<AudioListener>());
            Assert.IsTrue(p.transform.Find("BodyVisual").gameObject.activeSelf);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ApplyLocalSetup_EnablesOwnView_AndPlacesAtSpawn()
        {
            GameObject p = CreatePlayer();
            NetworkPlayer np = p.GetComponent<NetworkPlayer>();
            np.ApplyLocalSetup(1);
            yield return null;
            Assert.IsTrue(p.GetComponent<FirstPersonController>().enabled);
            Assert.IsTrue(p.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(p.transform.Find("Main Camera").gameObject.activeInHierarchy);
            Assert.IsFalse(p.transform.Find("BodyVisual").gameObject.activeSelf);
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).x, p.transform.position.x, 0.05f);
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).z, p.transform.position.z, 0.05f);
            Assert.AreEqual(270f, p.transform.eulerAngles.y, 0.5f);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsTrue(p.GetComponent<CharacterController>().isGrounded);
            Assert.AreEqual(0.03f, p.transform.position.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator ApplyRemoteSetup_DisablesInputAndCamera_AndDoesNotTouchCursor()
        {
            GameObject p = CreatePlayer();
            NetworkPlayer np = p.GetComponent<NetworkPlayer>();
            Cursor.lockState = CursorLockMode.None;
            np.ApplyRemoteSetup();
            yield return null;
            Assert.IsFalse(p.GetComponent<FirstPersonController>().enabled);
            Assert.IsFalse(p.GetComponent<CharacterController>().enabled);
            Transform cam = p.transform.Find("Main Camera");
            Assert.IsFalse(cam.gameObject.activeInHierarchy);
            Assert.IsFalse(cam.GetComponent<AudioListener>().isActiveAndEnabled);
            Assert.IsTrue(p.transform.Find("BodyVisual").gameObject.activeSelf);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "Spawning a remote player must not unlock the local cursor.");
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: FAIL — `PlayerSlots`, `PlayerBodyAnimator`, `NetworkPlayer` ยังไม่มี (compile error) และยังไม่มีพรีแฟบที่ `Resources/Network/NetworkPlayer`

- [ ] **Step 3: เขียน `PlayerSlots.cs`, `PlayerBodyAnimator.cs`, `NetworkPlayer.cs`**

- `PlayerSlots` — จุดเกิด 4 จุดบนพื้นห้อง 20×20 ม. (ช่องโล่ง ไม่ทับกล่อง/เสา) และหันเข้ากลางห้อง:

| slot | SpawnPosition | yaw |
|---|---|---|
| 0 | `(-8.2f, 0.05f, 0f)` | 90 |
| 1 | `(8.2f, 0.05f, 0f)` | 270 |
| 2 | `(0f, 0.05f, -8.2f)` | 0 |
| 3 | `(0f, 0.05f, 8.2f)` | 180 |

- `PlayerBodyAnimator` ตาม Interfaces; ฟิลด์ `[SerializeField]` 4 ตัว (`leftLeg`, `rightLeg`, `leftArm`, `rightArm`) ให้ `Configure` ตั้งค่า
- `NetworkPlayer` ตาม Interfaces; ฟิลด์ `[SerializeField]` (`controller`, `characterController`, `firstPersonRig` = GameObject `Main Camera`, `bodyVisual` = GameObject `BodyVisual`, `bodyAnimator`) ตั้งโดย prefab builder ผ่าน `SerializedObject`; พฤติกรรม:
  - `OnNetworkSpawn()`: ถ้า `IsOwner` → `ApplyLocalSetup(PlayerSlots.SlotFor(OwnerClientId))` ไม่งั้น → `ApplyRemoteSetup()`
  - `ApplyLocalSetup(int slot)` — ลำดับสำคัญ: `Slot = slot; characterController.enabled = false; transform.SetPositionAndRotation(PlayerSlots.SpawnPosition(slot), PlayerSlots.SpawnRotation(slot)); characterController.enabled = true; firstPersonRig.SetActive(true); bodyVisual.SetActive(false); controller.enabled = true;`
  - `ApplyRemoteSetup()`: `controller.enabled = false; characterController.enabled = false; firstPersonRig.SetActive(false); bodyVisual.SetActive(true);`
  - `Update()`: ถ้า `!IsSpawned` หรือ `Time.deltaTime <= 0` ให้ return; ถ้า `IsOwner` → ถ้า `controller.enabled` ให้ `float speed = controller.HorizontalSpeed;` แล้วถ้า `Mathf.Abs(_moveSpeed.Value - speed) > 0.05f` → `_moveSpeed.Value = speed;`; ไม่งั้น (remote) → `bodyAnimator.Tick(_moveSpeed.Value, Time.deltaTime);`

- [ ] **Step 4: เขียน `Assets/Editor/NetworkPlayerPrefabBuilder.cs`**

`namespace ChromaDemo.EditorTools` static class ตาม Interfaces: `Directory.CreateDirectory("Assets/Resources/Network"); Directory.CreateDirectory("Assets/Materials/Network"); AssetDatabase.Refresh();` แล้วสร้าง material `M_PlayerBody.mat` (URP/Lit; ถ้ามีอยู่แล้วให้อัปเดต), สร้าง hierarchy ตามที่ระบุใน Interfaces, ผูก `FirstPersonController.playerCamera` และฟิลด์ของ `NetworkPlayer`/`PlayerBodyAnimator` ด้วย `SerializedObject` (ตาม pattern ใน `Phase1TestSceneBuilder.BuildPlayer`), ตั้ง `fpc.enabled = false` และ `camGo.SetActive(false)` ก่อน `PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)`, ลบ `root` ชั่วคราวด้วย `Object.DestroyImmediate`, `AssetDatabase.SaveAssets(); AssetDatabase.Refresh();` แล้ว log `[NetworkPlayerPrefabBuilder] Built ...` และคืนพรีแฟบที่โหลดจาก `PrefabPath`

- [ ] **Step 5: รัน builder**

Run: Unity Editor เมนู **ChromaDemo > Network > Rebuild Network Player Prefab** (หรือ MCP `custom_unity` execute menu item)
Expected: Console แสดง `[NetworkPlayerPrefabBuilder] Built Assets/Resources/Network/NetworkPlayer.prefab` ไม่มี error; มีไฟล์ `.prefab` และ `.mat` เกิดขึ้น

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — tests ใหม่ Task 2 ทั้ง 9 ตัว (PlayerSlots 3, PlayerBodyAnimator 3, NetworkPlayer 3) + ของ Task 1 + Phase1 เดิม 6 ตัว

---

### Task 3: ฉาก `Coop_Test` + เมนู Host/Join (IP:port)

**Files:**
- Modify: `Assets/Editor/Phase1TestSceneBuilder.cs` (แค่เปลี่ยน access modifier เป็น `internal`: `MaterialSet`, `CreateMaterials`, `ConfigureLighting`, `BuildEnvironment`, `BuildLights`)
- Create: `Assets/Editor/CoopTestSceneBuilder.cs`
- Create: `Assets/Scripts/Network/ConnectionMenu.cs`
- Generated by builder: `Assets/Scenes/Coop_Test.unity`
- Test: `Assets/Tests/PlayMode/CoopSceneTests.cs`

**Interfaces:**
- Consumes: `NetworkSession` + ค่าคงที่ status (Task 1), `ConnectionSettings` (Task 1), `NetworkPlayer` prefab (Task 2), `Phase1TestSceneBuilder` internals
- Produces:
  - `ChromaDemo.ConnectionMenu` : `MonoBehaviour`:
    - `[SerializeField] private NetworkSession session;`
    - `public void RequestHost()` · `public void RequestJoin()` · `public void RequestLeave()` (เรียกได้จากปุ่มและจาก tests)
    - สร้าง UI ใน `Awake()` และมีอยู่ตลอดอายุฉาก (ชื่อตายตัว):
      - `ConnectionCanvas` (Canvas renderMode `ScreenSpaceOverlay` + CanvasScaler + GraphicRaycaster) เป็นลูกของ GameObject `ConnectionMenu`
      - `ConnectionCanvas/ConnectionPanel` (Image สี (0,0,0,0.65), anchor top-left, anchoredPosition (16,-16), sizeDelta (360,190))
      - `.../AddressInput` (`InputField`, ข้อความเริ่มต้น `127.0.0.1`, anchoredPosition (16,-16), size (200,32)) · `.../PortInput` (`InputField`, `7777`, (224,-16), (120,32))
      - `.../HostButton` (`Button` label `Host`, (16,-58), (150,36)) · `.../JoinButton` (`Join`, (178,-58), (150,36)) · `.../LeaveButton` (`Leave`, (16,-102), (328,36))
      - `.../StatusText` (`Text`, (16,-146), (328,36), fontSize 16) — ข้อความ статуสอดคล้องกับ `NetworkSession.Status`
      - GameObject `ConnectionEventSystem` (ลูกของ `ConnectionMenu`): `EventSystem` + `UnityEngine.InputSystem.UI.InputSystemUIInputModule` (เรียก `AssignDefaultActions()`)
      - ฟอนต์ทุกตัว: `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`; ตัวหนังสือสีขาว
    - `Awake()`: ถ้า `session == null` → `session = FindFirstObjectByType<NetworkSession>();` แล้วสร้าง UI; `Start()`: subscribe `session.StatusChanged` และแสดง `session.Status` เริ่มต้น; `OnDestroy()`: unsubscribe; `Update()`: `RefreshControls()`
    - `RefreshControls()`: `bool active = session != null && session.IsActive;` → `_hostButton.interactable = _joinButton.interactable = _addressField.interactable = _portField.interactable = !active; _leaveButton.interactable = active;`
    - `RequestHost()`: ถ้าไม่มี `session` → เขียน status ผ่าน `_statusText` ว่า `"No NetworkSession in scene."`; ถ้า `!ConnectionSettings.TryParsePort(_portField.text, out ushort port)` → `SetStatus(NetworkSession.InvalidPortStatus)`; ไม่งั้น `session.StartHost(port)`
    - `RequestJoin()`: ถ้าไม่มี `session` → เหมือนข้างบน; ถ้า `!ConnectionSettings.TryNormalizeAddress(_addressField.text, out string address)` → `SetStatus(NetworkSession.EmptyAddressStatus)`; ถ้า `!TryParsePort(...)` → `SetStatus(NetworkSession.InvalidPortStatus)`; ไม่งั้น `session.StartClient(address, port)`
    - `RequestLeave()`: `session?.Leave()`
    - `HandleStatusChanged(string status)`: เขียน status ลง `_statusText`
  - Editor: `ChromaDemo.EditorTools.CoopTestSceneBuilder` — `public const string ScenePath = "Assets/Scenes/Coop_Test.unity";` · `public static void Build()` · menu `[MenuItem("ChromaDemo/Coop/Rebuild Coop_Test Scene")]`
  - ฉาก `Assets/Scenes/Coop_Test.unity`: Environment/Pillars/Props/Structure/Lighting เหมือน `Phase1_Test` (จาก builder เดิม), ไม่มี GameObject `Player` ในฉาก, มี `NetworkManager` (NetworkManager + UnityTransport + NetworkSession) และ `ConnectionMenu` (ConnectionMenu ผูก `session`), ลงทะเบียนใน Build Settings โดยเอา `Coop_Test` ไว้ **index 0** และคง `Phase1_Test` (enabled) ต่อจากนั้น

- [ ] **Step 1: เขียน failing test `Assets/Tests/PlayMode/CoopSceneTests.cs`**

```csharp
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class CoopSceneTests
    {
        [UnityTest]
        public IEnumerator Scene_HasConfiguredNetworkManager_WithPlayerPrefab_AndApproval()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            GameObject nmGo = GameObject.Find("NetworkManager");
            Assert.IsNotNull(nmGo, "NetworkManager object missing from Coop_Test.");
            NetworkManager nm = nmGo.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm);
            UnityTransport transport = nmGo.GetComponent<UnityTransport>();
            Assert.IsNotNull(transport);
            Assert.IsNotNull(nmGo.GetComponent<NetworkSession>());
            Assert.IsTrue(nm.NetworkConfig.ConnectionApproval);
            Assert.AreSame(transport, nm.NetworkConfig.NetworkTransport);
            GameObject prefab = nm.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<NetworkPlayer>());
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(GameObject.Find("Environment/Structure/Floor"));
            Assert.IsNotNull(GameObject.Find("Lighting/Light_CeilingWarm"));
        }

        [UnityTest]
        public IEnumerator Scene_HasConnectionMenu_AndNoStaticPlayer()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.IsNull(GameObject.Find("Player"), "Coop_Test must not contain a static Player.");
            Assert.IsNull(Object.FindFirstObjectByType<NetworkPlayer>());
            Assert.IsNotNull(Object.FindFirstObjectByType<ConnectionMenu>());
            GameObject canvas = GameObject.Find("ConnectionCanvas");
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.GetComponent<Canvas>().renderMode);
            const string panel = "ConnectionCanvas/ConnectionPanel/";
            Assert.AreEqual("127.0.0.1", GameObject.Find(panel + "AddressInput").GetComponent<InputField>().text);
            Assert.AreEqual("7777", GameObject.Find(panel + "PortInput").GetComponent<InputField>().text);
            Assert.IsNotNull(GameObject.Find(panel + "HostButton").GetComponent<Button>());
            Assert.IsNotNull(GameObject.Find(panel + "JoinButton").GetComponent<Button>());
            Assert.IsNotNull(GameObject.Find(panel + "LeaveButton").GetComponent<Button>());
            Assert.AreEqual(NetworkSession.DisconnectedStatus, GameObject.Find(panel + "StatusText").GetComponent<Text>().text);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: FAIL — `ConnectionMenu` ยังไม่มี / ฉาก `Coop_Test` ยังไม่มี (`Scene 'Coop_Test' couldn't be loaded`)

- [ ] **Step 3: เขียน `Assets/Scripts/Network/ConnectionMenu.cs`**

ตาม Interfaces ด้านบน (สร้าง UI ด้วยโค้ดใน `Awake`, helper สร้าง Text/InputField/Button ในไฟล์เดียวกัน; `portField.contentType = InputField.ContentType.IntegerNumber` ไม่บังคับ — validation จริงอยู่ใน `ConnectionSettings`)

- [ ] **Step 4: แก้ `Assets/Editor/Phase1TestSceneBuilder.cs` ให้แชร์ของเดิม**

เปลี่ยน `private struct MaterialSet` → `internal struct MaterialSet` และเปลี่ยน `CreateMaterials`, `ConfigureLighting`, `BuildEnvironment`, `BuildLights` จาก `private static` → `internal static` — **ห้ามแก้บรรทัดอื่น** ให้ `Build()` และผลลัพธ์ `Phase1_Test` เหมือนเดิมทุกประการ

- [ ] **Step 5: เขียน `Assets/Editor/CoopTestSceneBuilder.cs`**

`Build()` ทำตามลำดับ:
1. `Directory.CreateDirectory("Assets/Scenes"); AssetDatabase.Refresh();`
2. โหลดพรีแฟบ `AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPlayerPrefabBuilder.PrefabPath)`; ถ้า null ให้เรียก `NetworkPlayerPrefabBuilder.Build()`
3. `EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)`
4. `Phase1TestSceneBuilder.ConfigureLighting(); var mats = Phase1TestSceneBuilder.CreateMaterials(); Phase1TestSceneBuilder.BuildEnvironment(mats); Phase1TestSceneBuilder.BuildLights();`
5. สร้าง `GameObject("NetworkManager")`: `AddComponent<NetworkManager>()` → `AddComponent<UnityTransport>()` → `AddComponent<NetworkSession>()` แล้ว (ถ้า `nm.NetworkConfig == null` ให้ `nm.NetworkConfig = new NetworkConfig();`) ตั้ง `nm.NetworkConfig.NetworkTransport = transport; nm.NetworkConfig.PlayerPrefab = prefab; nm.NetworkConfig.ConnectionApproval = true; nm.AddNetworkPrefab(prefab);`
6. สร้าง `GameObject("ConnectionMenu")`: `AddComponent<ConnectionMenu>()` แล้วผูก private serialized `session` ผ่าน `SerializedObject` ให้ชี้ `NetworkSession` บน `NetworkManager`
7. `EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath);` แล้วอัปเดต `EditorBuildSettings.scenes`: เอา entry `ScenePath` (enabled) ไว้ index 0, คง entry เดิมอื่น ๆ (เช่น `Phase1_Test`) ตามลำดับ ไม่ให้ซ้ำ
8. `AssetDatabase.SaveAssets(); AssetDatabase.Refresh();` log `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity`

- [ ] **Step 6: รัน builder**

Run: Unity Editor เมนู **ChromaDemo > Coop > Rebuild Coop_Test Scene**
Expected: Console แสดง `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity` ไม่มี error; เปิดฉาก `Coop_Test` ใน Hierarchy เห็น Environment/Lighting/NetworkManager/ConnectionMenu (ไม่มี Player)

- [ ] **Step 7: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `CoopSceneTests` 2 ตัว + ทุก test ของ Task 1–2 + Phase1 เดิม 6 ตัว (ห้ามมี error เรื่อง `Phase1_Test` เปลี่ยน)

---

### Task 4: ทดสอบ host ครบวงจรบนฉากจริง + ตรวจรับ 2 อินสแตนซ์

**Files:**
- Test: `Assets/Tests/PlayMode/CoopHostPlayModeTests.cs`
- (ไม่มีไฟล์ runtime ใหม่ — แก้บั๊กถ้า test/ตรวจรับเจอ โดยไม่หลุด Interfaces)

**Interfaces:**
- Consumes: `NetworkSession`, `NetworkPlayer`, `PlayerSlots`, `Coop_Test` scene, `NetworkManager` (NGO), `InputTestFixture` + virtual Keyboard/Mouse (pattern เดียวกับ `FirstPersonControllerPlayModeTests`)
- Produces: ไม่มี API ใหม่ — ยืนยันผลลัพธ์ที่ทดสอบได้ของ Plan 1

- [ ] **Step 1: เขียน failing-then-passing test `Assets/Tests/PlayMode/CoopHostPlayModeTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class CoopHostPlayModeTests : InputTestFixture
    {
        private const ushort TestPort = 47791;
        private Keyboard _keyboard;
        private Mouse _mouse;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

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

        private IEnumerator StartHostInCoopScene(out NetworkManager nm, out NetworkSession session)
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            session = UnityEngine.Object.FindFirstObjectByType<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            Assert.IsTrue(session.StartHost(TestPort));
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!(nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsNotNull(nm.LocalClient, "Local client missing.");
            Assert.IsNotNull(nm.LocalClient.PlayerObject, "Host player was not spawned.");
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
        public IEnumerator Host_BootstrapsSession_AndSpawnsLocalOwnerPlayer()
        {
            yield return StartHostInCoopScene(out NetworkManager nm, out NetworkSession session);
            NetworkPlayer owner = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            Assert.IsNotNull(owner);
            Assert.IsTrue(owner.IsOwner);
            Assert.AreEqual(0, owner.Slot);
            Assert.AreEqual(NetworkSession.HostingStatus(TestPort, 1), session.Status);
            Assert.AreEqual(1, nm.ConnectedClientsIds.Count);
            Assert.IsTrue(owner.GetComponent<FirstPersonController>().enabled);
            Assert.IsTrue(owner.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(owner.transform.Find("Main Camera").gameObject.activeInHierarchy);
            Assert.IsFalse(owner.transform.Find("BodyVisual").gameObject.activeSelf);

            yield return WaitSeconds(0.5f);
            CharacterController cc = owner.GetComponent<CharacterController>();
            Assert.IsTrue(cc.isGrounded);
            Assert.AreEqual(PlayerSlots.SpawnPosition(0).x, owner.transform.position.x, 0.1f);
            Assert.AreEqual(PlayerSlots.SpawnPosition(0).z, owner.transform.position.z, 0.1f);

            yield return StopHost(session, nm);
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, session.Status);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>());
        }

        [UnityTest]
        public IEnumerator Host_LocalPlayer_Walks_AndPublishesMoveSpeed()
        {
            yield return StartHostInCoopScene(out NetworkManager nm, out NetworkSession session);
            NetworkPlayer owner = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            yield return WaitSeconds(0.3f);
            Vector3 start = owner.transform.position;

            Press(_keyboard.wKey);
            yield return null;
            yield return null;
            yield return WaitSeconds(0.75f);
            Assert.Greater(owner.transform.position.x - start.x, 2.3f, "Owner player did not walk forward on +X.");
            Assert.Greater(owner.MoveSpeed, 3.5f, "MoveSpeed NetworkVariable was not published while walking.");
            Release(_keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.Less(owner.MoveSpeed, 0.1f, "MoveSpeed should return to ~0 after stopping.");

            yield return StopHost(session, nm);
        }
    }
}
```

- [ ] **Step 2: รัน tests — ต้องผ่าน (ถ้า fail ให้แก้โค้ด production ตาม error ไม่ใช่แก้ test ให้อ่อนลง)**

Run: Test Runner > PlayMode > Run All
Expected: **passed ทั้งหมด / 0 failed** — 6 Phase1 เดิม + `ConnectionApprovalPolicyTests` 3 + `ConnectionSettingsTests` 3 + `NetworkSessionTests` 3 + `PlayerSlotsTests` 3 + `PlayerBodyAnimatorTests` 3 + `NetworkPlayerTests` 3 + `CoopSceneTests` 2 + `CoopHostPlayModeTests` 2 = 28 methods (ถ้า Test Runner นับ TestCase แยก จะเห็น 46 passed)

- [ ] **Step 3: ตรวจรับด้วยมือ — 2 อินสแตนซ์ในเครื่องเดียวกัน**

1. เปิดฉาก `Coop_Test` ใน Editor แล้วกด **Play** → คลิก **Host** → คาดเห็น StatusText `"Hosting on port 7777 (players 1/4)"` และมุมมองกล้องของผู้เล่นอยู่ที่จุดเกิดฝั่งตะวันตก มองเห็นห้อง greybox (ไม่มีตัวผู้เล่นเองบังกล้อง)
2. สร้าง Windows build: **File > Build Profiles > Windows > Build** ไปที่ `Builds/Windows/MidnightHarvest.exe` (`Coop_Test` เป็นฉาก index 0)
3. เปิด `MidnightHarvest.exe` (หน้าต่างที่ 2) → ช่อง Address เป็น `127.0.0.1` พอร์ต `7777` → คลิก **Join** → คาดเห็น StatusText `"Connected to 127.0.0.1:7777"` และฝั่ง Host เปลี่ยนเป็น `"Hosting on port 7777 (players 2/4)"`
4. ทั้งสองหน้าต่าง: เห็นตัวละครอีกคนเป็น capsule หัว/แขน/ขา (สีอุ่น) อยู่ที่จุดเกิดอีกฝั่ง (ไม่มีตัวผู้เล่นเองซ้อนในกล้องของตัวเอง) — ในหน้าต่างหนึ่งกด WASD/Shift/Space/ขยับเมาส์ → อีกหน้าต่างเห็นตัวละครเดิน/วิ่ง/กระโดด/หันตาม และแขนขาแกว่งเป็นจังหวะตอนเดิน-วิ่ง หยุดเมื่อยืนนิ่ง
5. กด **Esc** เพื่อปลดเมาส์แล้วคลิก **Leave** ที่หน้าต่าง client → ฝั่ง Host เห็นตัวรีโมตหายไปและสถานะกลับเป็น `"Hosting on port 7777 (players 1/4)"`; คลิก **Leave** ที่ Host → สถานะ `"Disconnected"` และปุ่ม Host/Join กลับกดได้
6. (ถ้าทำได้) ทดสอบ LAN: เครื่องที่ 2 เปิด exe เดียวกัน กรอก IP ในวง LAN ของเครื่อง Host (ดูจาก `ipconfig`) พอร์ต 7777 → Join; ครั้งแรกอาจมี Windows Firewall ถาม ให้ Allow

- [ ] **Step 4: ตรวจว่า Phase1 เดิมไม่เสีย**

Run: เปิดฉาก `Phase1_Test` กด Play 1 ครั้ง (หรือดูผล test เดิม 6 ตัวใน Step 2)
Expected: ตัวละคร FPS เดิมเดิน/วิ่ง/กระโดด/มองได้เหมือนเดิม ไม่มี NetworkManager หรือ UI โผล่ในฉาก

- [ ] **Step 5: บันทึกผลลงในรายงาน (ไม่ต้อง commit — ไม่มี git)**

รายงาน: จำนวน test ที่ผ่าน, ผลตรวจ 2 อินสแตนซ์, ไฟล์ที่สร้าง/แก้ และบั๊กที่เจอ/แก้ (ถ้ามี)

---

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §2 เป้าหมาย "ทีมเล่นร่วมกันได้จริงแบบ Minecraft: host เปิดเซิร์ฟเวอร์ คนอื่นเชื่อม IP" → Task 1–4; §4 โครงข่าย NGO+UTP host/IP → Task 1; §3 Unity 6000.3.30f1/URP/PC/RTX 3050 → Global Constraints; §5.8 greybox primitives/ScriptableObject ภายหลัง → Task 2 ใช้ primitives, ไม่ hardcode ข้อมูลเกม; §5.2 ผู้เล่น 1–4 คน (รองรับเล่นเดี่ยว) → `ConnectionApprovalPolicy.MaxPlayers = 4`, host เดียวเล่นได้; §6 ของเดิม (FPS controller + Phase1_Test + 6 tests) → คงไว้ไม่แตะ; §7 โครงข่าย host/join → แผนนี้เลือก owner-authoritative สำหรับตัวผู้เล่น + server-authoritative สำหรับของโลก (ระบุใน Architecture ให้แผนถัดไปใช้ต่อ) ส่วนฟีเจอร์เกมอื่นทั้งหมดอยู่ใน "แผนถัดไป"
- **Step scan:** ทุก step มีชื่อไฟล์/ชื่อเมธอด/ค่าตัวเลข/ข้อความ status หรือ test code ชัดเจน; ส่วน body ที่ยาว/สำคัญ (`NetworkSession`, `NetworkPlayer`, `ConnectionMenu`) อธิบายพฤติกรรมเป็นข้อ ๆ ไม่ได้เขียนโค้ดทั้งไฟล์
- **Type consistency:** `ConnectionApprovalPolicy.MaxPlayers` (4) ถูกใช้โดย `PlayerSlots` และ `NetworkSession.HostingStatus`; `NetworkSession` ใช้ `ConnectionSettings.TryNormalizeAddress`; `NetworkPlayer` เรียก `PlayerSlots.SlotFor(ulong)`, `PlayerBodyAnimator.Tick(float,float)`; ชื่อ GameObject/UI path ตรงกันระหว่าง builder, `ConnectionMenu`, `CoopSceneTests`; ชื่อ assembly `Unity.Netcode.Runtime`, `UnityEngine.UI` ตรงกับ asmdef
- **Review Focus:** ทั้ง 5 ข้อมี test อยู่ใน Task ที่รับผิดชอบตามรายการด้านบนแล้ว
- **Proportion:** แผนยาวกว่า GDD เพราะเป็นแผน subsystem เดียวที่มี test code ประกอบ; ไม่มี implementation body ของทั้งไฟล์
- **ความเสี่ยงที่ผู้ตรวจควรรู้:** (1) การเพิ่ม package ต้องให้ Unity resolve จาก registry (เครื่องต้องต่อเน็ตได้ตอน Task 1 Step 4) (2) `NetworkTransform` โหมด Owner ต้องเป็น NGO 2.x (pin 2.14.0 ไว้แล้ว) (3) การตรวจ "client เห็น host" จริงเป็นขั้น manual ใน Task 4 เพราะ PlayMode test ในโปรเซสเดียวทดสอบได้แค่ฝั่ง host; ถ้าอยากได้ automated 2-peer test เพิ่มทีหลังสามารถเพิ่ม Multiplayer Play Mode/Virtual Players เป็นแผนแยกได้ (4) ตัวรีโมตอาจเห็นผู้เล่นเกิดที่ (0,0,0) ชั่วครู่ 1–2 tick ก่อน `NetworkTransform` ส่งตำแหน่งจุดเกิดจาก owner — ยอมรับได้ในรอบ greybox
