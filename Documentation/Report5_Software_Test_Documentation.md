# Capstone Project Report: Report 5 – Software Test Documentation

**Project Name:** LumiWorld  
**Course / Milestone:** SWP490 – Review 2 (Defense 1.1)  
**Document Code:** `LumiWorld_Report5_TestDoc_v1.0`  
**Issue Date:** 02/12/2026  
**Baseline Code:** Game Client (`MapBuilding` branch, commit `5d8d6aa6`) & Backend (`origin/backend`, commit `fe9b20ef`)  
**Source Specification:** *LumiWorld Workflow Specification* (26 Workflows `WF-01`–`WF-26`, 59 Business Rules `BR-01`–`BR-59`, 237 Test Cases `TC-01-01`–`TC-26-06`)

---

## I. Record of Changes

| Date | A*M, D | In charge | Change Description |
|---|---|---|---|
| 29/11/2026 | A | Team (Lunacy / QA) | Initialized workflow-driven test specification (`WF-01`..`WF-26`, 237 test cases) from SRS §3, §5 and codebase inspection. |
| 30/11/2026 | M | Team | Renumbered core workflows to `WF-01`..`WF-06` and non-core workflows to `WF-07`..`WF-26` to match F-Caps submission and SWP490 Review 2 alignment. |
| 02/12/2026 | A | QA & Dev Team | Compiled full Report 5 Test Documentation, Unit Test Matrix ([Report5_Unit_Test.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Unit_Test.csv)), and Functional Test Report ([Report5_Test_Report.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test_Report.csv)); recorded verified Round 1 Pure C# results and verified source gaps. |

*\*A - Added, M - Modified, D - Deleted*

---

## II. Testing Documentation

### 1. Scope of Testing

#### 1.1 Test Objectives
1. Verify that all **6 Core Workflows (`WF-01`–`WF-06`)** and **20 Supporting Workflows (`WF-07`–`WF-26`)** work end-to-end according to the *LumiWorld Workflow Specification*, SRS §3/§5, and GDD v1.2.0.
2. Verify all **59 Business Rules (`BR-01`–`BR-59`)** and state transitions across **16 State Machines (`STATE-01`–`STATE-16`)**, including negative/forbidden transitions and idempotency guards.
3. Validate client–server data integrity (no item/coin/gem duplication or unintended loss per `BR-01`, optimistic concurrency via save `baseRevision` per `BR-35`, `Idempotency-Key` enforcement per `BR-23`, and verified VNPay HMAC-SHA512 payment crediting per `BR-33`–`BR-34`).
4. Satisfy **SWP490 Defense 1.1 (Review 2)** readiness criteria:
   - 100% of core workflows demonstrable end-to-end (at least 1 main scenario + 1 exception scenario each).
   - Total functional test cases ≥ `3F + W + T + N`.
   - Pass rate ≥ 90% overall, 100% on mandatory main flows, ≥ 50% automated in CI, and 0 open Critical/High defects before Viva.

#### 1.2 Features In Scope

| Feature / Area | SRS / GDD Reference | Workflows | Priority | Test Types |
|---|---|---|---|---|
| **Authentication & Session Guard** | SRS FR-01.01, 01.06 · SCR-01, 02 | `WF-07` | High | Functional, Security, Network |
| **Cloud Save & Multi-Device Sync** | SRS FR-01.02–01.06 · GDD 3.4.14 | `WF-08`, `WF-09` | High | Functional, Concurrency, Recovery |
| **Hex Placement, Biomes & Expansion** | SRS FR-02.01–02.05, FR-03.01–03.04 · GDD 4.1 | `WF-01`, `WF-10`, `WF-12` | High | Functional, Geometry/Unit, UI |
| **Island Progression (Wet Island)** | SRS FR-08.03 · GDD 7.3 | `WF-11` | High | Functional, Economy |
| **River Network & Settlement Clusters** | SRS FR-17.01–17.06, FR-02.02 · GDD 4.3 | `WF-13`, `WF-14` | High | Functional, Algorithm/Unit, Server Validation |
| **Production, Hunger Care & Crafting** | SRS FR-04.03–04.08, FR-05, FR-06 · GDD 4.2 | `WF-02`, `WF-17`, `WF-18` | High | Functional, Time/Simulation, Balance |
| **Natural Disasters & Wild Alpha Taming** | SRS FR-09.01–09.07, FR-16.01–16.06 · GDD 4.4, 5 | `WF-04`, `WF-15`, `WF-16` | High | Functional, Minigame Physics, State Machine |
| **Creation Lab (Breeding)** | SRS FR-18.01–18.09 · GDD 4.5 | `WF-05` | High | Functional, Probability/Unit, Gem API |
| **Card Shop, Order Board & Achievements** | SRS FR-07.02–07.05, FR-08.01–08.02 · GDD 7.1–7.2 | `WF-19`, `WF-20`, `WF-21` | High | Functional, Economy, Time |
| **Player Market & Direct Card Swap** | SRS FR-11.01–11.14, FR-12.01–12.06 | `WF-03`, `WF-23` | High | Functional, Concurrency, Idempotency |
| **World Share, Map & Read-Only Visits** | SRS FR-10.01–10.05, FR-13.01 | `WF-22` | High | Functional, Authorization, Snapshot Size |
| **Gem Top-Up (VNPay Sandbox)** | Proposed FR-19.01–19.07 · SCR-13 | `WF-06` | High | Functional, Security (HMAC), Integration |
| **Admin Portal (`/admin`)** | SRS FR-14.01–14.06 · SCR-12 | `WF-24`, `WF-25`, `WF-26` | Medium | Functional, RBAC, Audit Logging |

#### 1.3 Features Out of Scope (Current Iteration)

| Out of Scope Item | Reason |
|---|---|
| **Creature Sickness & Medicine (`FR-04.04`, `FR-04.06`)** | Planned for Iteration 2; `STATE-04` `Sick`/`Recovering` states have no runtime setters in current build (`WF-02` D6). |
| **Birth Year, Parental Consent & Playtime Limit (`FR-15.01`–`15.04`)** | Planned; current registration (`WF-07`) collects username and password only. |
| **Real-Money VNPay Production Payments** | Testing uses **VNPay Sandbox** only (`WF-06`). |
| **Server-Held Coins Escrow (`BR-09`) & Individual Creature Lock Registry (`BR-13`)** | Iteration 2 target design; Iteration 1 uses client-side Coins & pending operation recovery (`BR-24`). |
| **Read-Only Views (Leaderboard, Collection Book, Admin Stats, Tutorial)** | Change no business object state (fail Workflow Question 3); covered by smoke/API checks only. |

#### 1.4 Glossary

| Term | Meaning |
|---|---|
| **Build** | A packaged client/server version submitted for testing (e.g., Unity Client `MapBuilding` + `Lumi.Api`). |
| **Smoke Test** | A ~15-minute verification that the build launches, authenticates, and executes core actions without crashes. |
| **Regression Test** | Re-running automated suites and impacted workflows after code fixes to ensure no existing functionality broke. |
| **Pure C# Suite** | Standalone `.NET 8` test executables under `Tests/` that compile production C# scripts directly against managed stand-ins for fast CI execution. |
| **Idempotency-Key** | Unique client-generated operation key (`OpKeys`) sent on mutating HTTP `POST` requests so retries never duplicate effects (`BR-23`). |

---

### 2. Test Strategy

#### 2.1 Testing Types

| Test Type | Objective | Method / Technique | Completion Criteria |
|---|---|---|---|
| **Unit Testing** | Verify isolated mathematical, state, timer, recipe, and rule calculations. | Equivalence partitioning, boundary value analysis (`N`/`A`/`B` cases), Pure C# harnesses (`Tests/`) & Unity EditMode (`Assets/Tests/Editor/`). | 100% of unit test cases pass (`Report5_Unit_Test`). |
| **Integration Testing** | Verify multi-component & client–server interactions (SaveSync + Economy + OrderBoard; Market + Inbox + DB transactions). | In-memory fake clocks/stores (`Tests/Time/IntegrationChecks.cs`), PlayMode component lifecycle (`PlayModeWorkflowTests.cs`), and `Lumi.Api.Tests` against `lumi_test` PostgreSQL. | Zero data loss/duplication (`BR-01`); concurrency races resolved cleanly. |
| **System / Workflow Testing** | Validate all 26 workflows (`WF-01`–`WF-26`) end-to-end across UI, client state, and Staging server. | Scripted test cases (`TC-01-01`..`TC-26-06`) in `Report5_Test_Report`, plus live demo scenarios (`DS-01a/b`..`DS-06a/b`). | ≥ 90% pass rate overall; 100% main path pass. |
| **Regression Testing** | Ensure fixes or merges do not break existing workflows. | Run `Tests/Run-AllChecks.ps1`, Unity Test Runner, and `dotnet test` on every PR/merge to `MapBuilding` / `backend`. | 0 regressions in previously passing suites. |
| **Security & Authorization** | Verify JWT expiry (`168h`), suspension blocking (`403`), admin RBAC, read-only visit guards (`BR-02`), and VNPay HMAC-SHA512 signature checks (`BR-33`). | Negative API & PlayMode tests, tampered IPN payload tests, cross-account access attempts. | 100% of unauthorized/tampered requests rejected with exact problem codes. |
| **Network & Recovery** | Verify retry/idempotency on network loss, offline timer progression, and save conflict (`409 SAVE_CONFLICT`) recovery. | Simulated disconnects, fake time jumps, concurrent upload tests (`TC-03-09`, `TC-04-09`, `TC-09-02`, `TC-09-06`). | Pending ops complete once; stale saves never overwrite newer server revisions. |
| **Performance & Usability** | Ensure acceptable FPS/load times on target PC & snapshot payloads ≤ 300 KB (`BR-25`) / save parts ≤ 1 MB (`BR-42`). | Unity Profiler, payload byte-size assertions, moderated playtest observation. | Snapshot ≤ 300 KB; no Critical/Major UI blockers. |

#### 2.2 Test Levels

| Type of Tests | Unit | Integration | System | Acceptance / Defense Demo |
|---|:---:|:---:|:---:|:---:|
| Functional / Business Rules (`BR-01`–`BR-59`) | X | X | X | X |
| State Machine Transitions (`STATE-01`–`STATE-16`) | X | X | X | |
| Economy & Time Simulation (`GameClock`, `TimerService`) | X | X | X | |
| Client–Server API & Concurrency (`Lumi.Api`) | | X | X | X |
| Security / RBAC / Payment HMAC | X | X | X | |
| UI Drag-Drop, HUD & Demo Scenarios | | | X | X |

- **Unit Level:** Isolated pure functions/classes (`HexCoordinates`, `SettlementClusterCalculator`, `BiomeBuffCalculator`, `RiverAutoTileSolver`, `GameClock`, `TimerService`, `CreatureCareService`, `CraftingCalculator`, `BreedingRecipe`, `MarketRules`, `DisasterBalance`, `IslandAccessService`, `CardShop`).
- **Integration Level:** Cross-module & API boundaries (`GameTimeRuntime` + `OrderBoardSystem` + `EconomySaveSystem`; `CreatureFoodTransferService` + `ResourceInventory`; `MarketEndpoints` + `ListingExpiryService` + `InboxEndpoints`; `PlayModeWorkflowTests`).
- **System Level:** Full Unity Client connected to Staging `LumiServer` (HTTPS via Cloudflare Tunnel / Caddy) + PostgreSQL 18 + VNPay Sandbox.
- **Acceptance Level:** SWP490 Defense 1.1 live demo of `WF-01`–`WF-06` main & exception scenarios + admin (`WF-24`).

#### 2.3 Supporting Tools

| Purpose | Tool | Vendor / In-house | Version |
|---|---|---|---|
| Pure C# Automated Runner | PowerShell + Bundled .NET SDK (`Tests/Run-AllChecks.ps1`) | Microsoft / In-house | .NET 8.0 (via Unity 6000.5.1f1) |
| Unity Automated Testing | Unity Test Framework (NUnit `EditMode` & `PlayMode`) | Unity Technologies | Unity `6000.5.1f1` |
| Backend Automated Testing | `xUnit` + `Microsoft.AspNetCore.Mvc.Testing` (`Lumi.Api.Tests`) | xUnit / Microsoft | .NET 8.0 / 9.0 |
| Database (Test & Staging) | PostgreSQL 18 (`lumi`, `lumi_test`) + `Staging/docker-compose.yml` | PostgreSQL / Docker | PostgreSQL 18 |
| Staging Tunnel & HTTPS | Cloudflare Tunnel / Caddy | Cloudflare / Caddy | Current |
| Payment Sandbox | VNPay Sandbox Gateway | VNPay | Sandbox v2.1 |
| Test Documentation & Tracking | Markdown + Excel CSV (`Report5_Unit_Test.csv`, `Report5_Test_Report.csv`) + Git | GitHub | Current |

---

### 3. Test Plan

#### 3.1 Human Resources

| Worker / Member | Role | Specific Responsibilities & Workflow Ownership |
|---|---|---|
| **Đỗ Quang Vinh** | Dev / Workflow Owner | Owns **WF-01** (*Establish the first functional biome*) + World/Hex/River/Settlement/Wild Taming (`WF-10`–`WF-16`) & `Tests/World/`. |
| **Võ Minh Toàn** | Dev / Workflow Owner | Owns **WF-02** (*Restore creature production with crafted food*) + Time Core, Care, Crafting, Order Board (`WF-17`, `WF-18`, `WF-20`) & `Tests/Care/`, `Tests/Crafting/`, `Tests/Time/`. |
| **Nguyễn Bá Tuấn Anh** | Dev / Workflow Owner | Owns **WF-03** (*Trade resources and Creature Cards on the market*) + SaveSync, Card Shop, Achievements, Card Swap (`WF-07`–`WF-09`, `WF-19`, `WF-21`, `WF-23`) & `Tests/OnlineClient/`, `Tests/Run-UnityTests.ps1`. |
| **Nguyễn Chí Tân** | Dev / Workflow Owner | Owns **WF-04** (*Deliver an obstacle to another player's island*) + World Share/Visit, Disasters (`WF-15`, `WF-22`) & `Tests/Disasters/`. |
| **Nguyễn Phúc An Khang** | Dev / Workflow Owner | Owns **WF-05** (*Breed two creatures into a hybrid offspring*) (`BreedingManager`, `CreationLabUI`, `BreedingRecipe`). |
| **To Assign (Backend / Shared)** | Server / QA Coordinator | Owns **WF-06** (*Top up Gems through VNPay*), Admin workflows (`WF-24`–`WF-26`), Staging deployment (`Staging/seed-staging.ps1`), and Test Report aggregation. |

#### 3.2 Test Environment

| Component | Configuration / Tool | Provider / Location | Version |
|---|---|---|---|
| **Game Client** | Unity Editor & Windows Standalone Build (`Development` for debug; `Release` for RC) | Unity Hub | `6000.5.1f1` |
| **Backend API** | ASP.NET Core 8 Minimal API (`Lumi.Api`, port `8080`, `ASPNETCORE_ENVIRONMENT=Staging`) | `origin/backend` / Docker | `.NET 8.0` |
| **Database** | PostgreSQL 18 (`lumi` for staging, `lumi_test` for xUnit, migrations `001`–`010`) | Docker / Local | `18.x` |
| **HTTPS / Tunnel** | Cloudflare Tunnel or Caddy (`insecureHttpOption = 0` enforces `https://` in client) | Cloudflare / Caddy | — |
| **Payment Gateway** | VNPay Sandbox (`TMN_CODE`, `HASH_SECRET` configured in `.env`) | VNPay Sandbox | Sandbox |

**Target Device & Network Profiles (PC / Desktop & Staging):**

| Tier / Profile | Spec / Network Condition | Purpose |
|---|---|---|
| **Min Spec PC** | Windows 10/11, 8 GB RAM, Integrated GPU, 1280×720 | Baseline FPS & UI layout verification |
| **Standard Dev/Demo PC** | Windows 11, 16+ GB RAM, Dedicated GPU, 1920×1080 | Primary demo & Unity Test Runner environment |
| **Good Wi-Fi / LAN** | ~30 ms latency, 0% packet loss | Default baseline staging tests |
| **Offline / Reconnect** | 100% loss for 10–60 s, then restored | `Idempotency-Key` retry (`TC-03-09`, `TC-04-09`), `SaveSync` recovery (`TC-09-06`) |

**Staging Seed Data (`Staging/seed-staging.ps1`):**  
Repeatable script seeding `staging_admin`, `demo_vinh`, `demo_toan`, `demo_tan` (>72h account age for `BR-26`), `demo_tuananh`, `demo_buyer`, `demo_khang` (default password `LumiDemo2026!`).

#### 3.3 Test Milestones

| Milestone | Build / Scope | Target Window | Test Focus |
|---|---|---|---|
| **M1 – Pure C# Unit & Logic** | `MapBuilding` Pure C# suites (`Tests/`) | Completed (`02/12/2026`) | Core algorithms, Time Core, Care, Crafting, Islands, Disasters, OnlineClient |
| **M2 – Unity & Backend Integration** | `Assets/Tests/Editor/` + `Lumi.Api.Tests` | Review 2 Prep | Unity asset/PlayMode lifecycle + Server API/DB concurrency & payments |
| **M3 – Staging E2E & Demo Dry-Run** | Staging Docker + Cloudflare + VNPay Sandbox | Pre-Defense 1.1 | `WF-01`–`WF-06` demo scripts (`DS-01a/b`..`DS-06a/b`) & `WF-24` |
| **M4 – Defense 1.1 Sign-Off** | Frozen Release Candidate (`cheats` removed) | Defense 1.1 | Full regression pass, ≥ 90% pass rate, ≥ 50% CI automation, 0 Critical/High bugs |

#### 3.4 Smoke Test and Regression Strategy (Game Projects)

Every new build on `MapBuilding` or `backend` runs a **~15-minute smoke test** before deep testing:
1. Run `powershell -NoProfile -ExecutionPolicy Bypass -File Tests\Run-AllChecks.ps1` (must exit `0`).
2. Launch client, paste Staging `https://` URL, register/login (`WF-07`), and verify Main Menu (`Logged in as {name}`).
3. Place 3 connected Nature tiles + 1 Creature (`WF-01`) and verify slot becomes `Producing`.
4. Harvest resource, start a craft job, claim output, feed a hungry resident (`WF-02`).
5. Restart client and verify cloud save loads the exact biome & resident (`WF-09`).

**Regression Policy:** After fixing any defect (e.g., `G-05-6`), re-run the failed TC, all related TCs in the same workflow, and the full automated `Run-AllChecks.ps1` + Unity Test Runner suites.

#### 3.5 Entry, Suspension and Exit Criteria (Aligned with SWP490 Defense 1.1)

| Criteria | Conditions |
|---|---|
| **Entry** | Code compiles cleanly (`0` errors in `Assembly-CSharp.csproj` & `Lumi.Api`); Staging DB migrations `001`–`010` applied; `seed-staging.ps1` succeeds; `Tests/Run-AllChecks.ps1` passes. |
| **Suspension** | Client crashes on startup/login; > 30% of smoke checks fail; Staging server or PostgreSQL unreachable for > 2 hours; blocking schema mismatch (`SchemaCheck`). |
| **Exit (Viva Gate)** | 100% of planned test cases executed; overall pass rate **≥ 90%**; **100%** pass on main flows of mandatory features; **≥ 50%** of test cases automated in CI; **0** open Critical or High/Major defects; **100%** of core workflows (`WF-01`–`WF-06`) run end-to-end with **100%** main demo pass & **≥ 80%** exception demo pass. |

#### 3.6 Defect Management

| Severity | Definition | LumiWorld Example |
|---|---|---|
| **Critical** | Crash, data/currency/card loss, game unplayable | Breeding restart wipes incubation chamber & parents (`G-05-2`) |
| **Major (High)** | Core feature or BR broken with no workaround | Breeding fee deducted before `StartBreeding` fails without refund (`G-05-6`) |
| **Medium** | Feature partially broken, workaround exists or spec drift | Cyclone rain threshold is `4` in `DisasterBalance` vs `6` in spec (`TC-15-07`); Vietnamese error strings in `WF-08` (`G-08-1`) |
| **Minor (Low)** | Cosmetic, non-blocking visual/text polish | Settlement buff aura drawn visually without production multiplier (`G-14-1`) |

**Priority:** `P1 – Urgent` (blocks Defense 1.1 / fix now) · `P2 – High` (fix before milestone) · `P3 – Normal` · `P4 – Low`.  
**Lifecycle:** `New → Confirmed → In progress → Fixed → Verified → Closed` (or `Reopened`).

#### 3.7 Test Risks and Mitigation

| Risk | Impact | Likelihood | Mitigation |
|---|---|---|---|
| Backend `.sln`/DB missing on individual dev laptops | High | High | Use `Staging/docker-compose.yml` for shared PostgreSQL 18 + `Lumi.Api.Tests` CI runner. |
| Unity batchmode blocked when Editor is open | Medium | High | Close Editor before running `Tests/Run-UnityTests.ps1`, or run directly in Unity Test Runner. |
| Spec vs. Code drift (e.g., `CardShop.CanBuy`, `DisasterBalance.cycloneRainThreshold`) | Medium | Medium | Maintain `Tests/WORKFLOW_TEST_COVERAGE.md` and `Open Issues` list; align SRS/code before Viva. |
| VNPay Sandbox callback unreachable locally | High | Medium | Expose via Cloudflare Tunnel (`https://`) and verify `VnPayReconcileService` + QueryDR fallback (`TC-06-10`). |

---

### 4. Test Cases

#### 4.1 SWP490 §9.3 Minimum Formula Verification (`3F + W + T + N`)

- **$F$ (Mandatory Functional Feature Groups):** 19 feature groups (`FR-01`–`FR-19` in SRS §3.2–3.3 & proposed `FR-19`) → $3 \times 19 = 57$
- **$W$ (Main/Core Workflows):** 6 core workflows (`WF-01`–`WF-06`, exceeding the minimum 5 for 5 members) → $6$
- **$T$ (Main Entity State Transitions):** 48 documented transitions (valid + forbidden) across `STATE-01`–`STATE-16` → $48$
- **$N$ (Non-Functional Requirements):** 5 committed NFR checks (Snapshot ≤ 300 KB `BR-25`, Save part ≤ 1 MB `BR-42`, Auth rate limit 10/min `BR-40`, API timeout 20s `WF-07`, Config cache refresh ≤ 30s `BR-58`) → $5$
- **Minimum Required Test Cases:** $3(19) + 6 + 48 + 5 = \mathbf{116}$ test cases.
- **LumiWorld Actual Designed Test Cases:** **237 functional test cases** (`TC-01-01`..`TC-26-06`: 77 Core + 160 Supporting) + **Unit Test Suite** in [Report5_Unit_Test.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Unit_Test.csv) — **exceeding the minimum threshold by > 2×**.

#### 4.2 Test Case ID Conventions & Companion Files
- **Unit Test Cases:** Managed in [Report5_Unit_Test.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Unit_Test.csv) (and summary [Report5_Unit_Test.md](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Unit_Test.md)), using `FN-01`..`FN-20` and `UTCID01`..`UTCIDnn` mapped to `TC-ww-nn`.
- **System / Workflow Test Cases:** Managed in [Report5_Test_Report.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test_Report.csv) (and summary [Report5_Test_Report.md](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test_Report.md)), using `TC-<WF>-<NN>` (e.g., `TC-03-06`), categorized as `M` (Main path), `E` (Exception), `F` (Forbidden transition).

#### 4.3 Core Demo Scenarios (SWP490 §9.2)

| Demo ID | Workflow | Owner | Type | Scenario Summary |
|---|---|---|---|---|
| `DS-01a` / `DS-01b` | `WF-01` | Đỗ Quang Vinh | Main / Exception | Place 3 connected Nature tiles + compatible Creature + pick resource / Drop Creature on 2 tiles (`"Connect at least 3 matching biome tiles to house a creature."`) |
| `DS-02a` / `DS-02b` | `WF-02` | Võ Minh Toàn | Main / Exception | Harvest, craft food, claim, refill hungry resident / Claim with full Warehouse (`"Warehouse full! Clear space to claim finished goods."`) |
| `DS-03a` / `DS-03b` | `WF-03` | Nguyễn Bá Tuấn Anh | Main / Exception | Seller lists 10 units, Buyer purchases via inbox / Buy a lot Seller just cancelled (`409 LISTING_UNAVAILABLE`, Coins refunded) |
| `DS-04a` / `DS-04b` | `WF-04` | Nguyễn Chí Tân | Main / Exception | Visitor sends obstacle to >72h owner, starts on next login / Send obstacle to <72h account (`409 OBSTACLE_PROTECTED`, fee refunded) |
| `DS-05a` / `DS-05b` | `WF-05` | Nguyễn Phúc An Khang | Main / Exception | Breed Bramblet + Petaluff (40c), speed up with 50 Gems + Coins, hatch Braluff / Select only 1 parent (Confirm stays disabled) |
| `DS-06a` / `DS-06b` | `WF-06` | To Assign | Main / Exception | Buy smallest Gem package via VNPay Sandbox (`Paid`, +Gems once) / Cancel on VNPay page (`Cancelled`, 0 Gems) |
| `DS-24a` (Extra) | `WF-24` | Admin | Main | Suspend active player from `/admin`, player kicked to Login (`403 ACCOUNT_SUSPENDED`) |

---

### 5. Test Reports (Verified Status as of 02/12/2026)

#### 5.1 Executed Test Harnesses (Observed in Session)

| Harness / Suite | Command / Path | Result | Scope Covered |
|---|---|---|---|
| **World Pure C#** | `Tests\World\Run-WorldChecks.ps1` | **PASS (42/42 checks)** | `WF-01`, `WF-12`, `WF-13`, `WF-14`, `WF-15`, `WF-16` |
| **Islands Pure C#** | `Tests\Islands\Run-IslandChecks.ps1` | **PASS (5/5 checks)** | `WF-11` |
| **Disasters Pure C#** | `Tests\Disasters\Run-DisasterChecks.ps1` | **PASS (8/8 checks)** | `WF-15` |
| **OnlineClient Pure C#** | `Tests\OnlineClient\Run-OnlineClientChecks.ps1` | **PASS (28/28 checks)** | `WF-03`, `WF-04`, `WF-05`, `WF-09`, `WF-19`, `WF-20`, `WF-21`, `WF-22`, `WF-23` |
| **Care Pure C#** | `Tests\Care\Run-CareChecks.ps1` | **PASS (175 assertions)** | `WF-02`, `WF-17` |
| **Crafting Pure C#** | `Tests\Crafting\Run-CraftingChecks.ps1` | **PASS (14 groups / 241 assertions)** | `WF-02` |
| **Time Pure C#** | `Tests\Time\Run-TimeChecks.ps1` | **PASS (Time: 9 groups / 85 assertions; Integration: 34 assertions)** | `WF-02`, `WF-20` |
| **Unity EditMode & PlayMode** | `Assets/Tests/Editor/EditModeWorkflowTests.cs` (6 `[Test]`), `PlayModeWorkflowTests.cs` (6 `[UnityTest]`), `PlayModeUIWorkflowTests.cs` (15 `[UnityTest]`), `PlayModePlacementWorkflowTests.cs` (9 `[UnityTest]`) | **PASS (`36/36` tests passed in Unity Test Runner, `433.734s`)** | `WF-01`, `WF-03`, `WF-04`, `WF-05`, `WF-07`, `WF-08`, `WF-09`, `WF-10`, `WF-11`, `WF-13`, `WF-14`, `WF-15`, `WF-17`, `WF-18`, `WF-19`, `WF-20`, `WF-21`, `WF-23` |
| **Backend xUnit (`Lumi.Api.Tests`)** | `origin/backend` (`api/tests/Lumi.Api.Tests`, 9 files, 42 `[Fact]` methods) | **Blocked / Pending** (requires `backend` branch + `LumiApiFactory` & local PostgreSQL 18) | `WF-03`, `WF-04`, `WF-13`, `WF-14`, `WF-22`, `WF-23`, `WF-24`, `WF-25`, `WF-26` |

#### 5.2 Open Defects & Verified Source Gaps (Action Items Before Viva)

| Defect ID | Spec Gap | Severity / Priority | Verified Code Observation | Linked TCs |
|---|---|---|---|---|
| *(Closed)* | `G-05-6` | Verified Pass (`PlayMode`) | `CreationLabUI.TryConfirmBreed` (`CreationLabUI.cs:3035-3093`) charges fee only after `StartBreeding` succeeds (`TC_05_15` passed in Unity Test Runner). | `TC-05-15` |
| `DEF-05-02` | `G-05-2` | **Critical / P1** | `BreedingManager.cs` stores `chambers` in memory only; not serialized in `WorldSaveData` or `EconomySaveData` and timer uses `Time.deltaTime` (play time only). | `TC-05-13` |
| *(Closed)* | `G-05-7` | Verified Pass (`PlayMode`) | `CreationLabUI.cs:3691-3695` (`OnClaimCongratsClicked`) was fixed so only `BreedingManager.ClaimOffspring` grants 1 card (`TC_05_01` passed in Unity Test Runner). | `TC-05-01` |
| `DEF-15-01` | `G-15-1` | **Medium / P2** | Live disaster timers run while closed (`DisasterRuntimeManager`) vs SRS `FR-09.01/09.04`; `DisasterBalance.cs:105` has `cycloneRainThreshold = 4` vs spec `6`. | `TC-15-09`, `TC-15-07` |
| `DEF-18-01` | `G-18-1` | **Medium / P2** | `AutoFeedUI` stores setup in `PlayerPrefs` (per device) instead of account cloud save. | `TC-18-08` |
| `DEF-08-01` | `G-08-1` | **Minor / P3** | New Game failure notices in `SaveSync` are in Vietnamese instead of English (`TC-08-03` verified exact Vietnamese guard string). | `TC-08-03`..`06` |

#### 5.3 Metrics Summary & Viva Readiness Check

- **Total Planned Functional Test Cases:** `237` (core `77` + other `160`)
- **Automated Client TCs Executed & Passed (Round 1, 02/12/2026):** `138` distinct `TC-ww-nn` cases passed cleanly across `Tests/Run-AllChecks.ps1` (`7/7` Pure C# suites) + Unity Test Runner (`36/36` tests across `EditModeWorkflowTests`, `PlayModeWorkflowTests`, `PlayModeUIWorkflowTests`, and `PlayModePlacementWorkflowTests`, `433.734s`). (`42` backend xUnit facts authored on `origin/backend`.)
- **Known Failing TCs (Verified Source Gaps):** `3` (`TC-05-13` [G-05-2], `TC-15-09` [G-15-1 live timer behavior vs SRS contract], `TC-18-08` [G-18-1]). (`TC-05-01` / `G-05-7` and `TC-20-05` slot-0 baseline cancel guard are fixed and verified Pass.)
- **Pending Execution (Environment / Manual):** `96` (`84` requiring `Lumi.Api.Tests` / Staging DB / VNPay + `12` remaining manual/heavy-reload/20s-ad client cases).
- **Round 1 Summary Metrics:** Executed = `141 / 237` (`59.49%`); Passed = `138 / 141` (`97.87%` of executed, `58.23%` of total).
- **Viva Gate Status (Current):** Client automation exceeds `50%` coverage (`59.49%`) with `97.87%` pass rate of executed cases; **not yet eligible for Viva** until (1) `DEF-05-02` (`G-05-2`) is resolved or formally re-scoped, (2) Backend `Lumi.Api.Tests` are executed (`>= 90%` total pass rate), and (3) Staging demo dry-runs pass.

#### 5.4 AI Usage Declaration & Verification (SWP490 §10)
- **Tools Used:** AI coding/documentation assistant used to synthesize test cases from *LumiWorld Workflow Specification*, verify source LOC/logic, and format Report 5 artifacts.
- **Data Protection:** No production partner secrets, personal user data, or live VNPay/JWT keys were shared; all test data uses synthetic IDs (`tester_01`, `demo_*`, sandbox keys).
- **Verification & Honesty:** All Pure C# suite results (`42/42` World, `5/5` Islands, `8/8` Disasters, `28/28` OnlineClient, `175` Care assertions, `241` Crafting assertions, `85 + 34` Time assertions) were directly executed via `Tests/Run-AllChecks.ps1` and all `36/36` Unity EditMode/PlayMode/UI/Placement tests were verified in Unity Test Runner on `02/12/2026` without modifying outputs. Unrun suites (`Lumi.Api.Tests`, Staging, and remaining `12` manual client cases) are explicitly reported as `Pending` / `Blocked` rather than `Pass`.

#### 5.5 Sign-off

| Role | Name | Signature | Date |
|---|---|---|---|
| **QA / Test Coordinator** | *(Team Member)* | | |
| **Leader / Producer** | *(Team Member)* | | |
| **Supervisor** | *(Advisor)* | | |
