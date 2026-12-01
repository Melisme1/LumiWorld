# LumiWorld Workflow Test Coverage Matrix (`WF-01` .. `WF-26`, `237` Test Cases)

Aligned with **LumiWorld Workflow Specification (26 Workflows, 237 Test Cases `TC-01-01`..`TC-26-06`)**.

## Execution Harnesses & Latest Verified Status

- **Group 1 — Pure C# Client Suites (`Tests/Run-AllChecks.ps1`)** — **PASS (`ALL CLIENT CHECK SUITES PASSED CLEANLY.`)**:
  - `Tests/World/Run-WorldChecks.ps1` -> `42/42` checks passed (`WF-01`, `WF-12`, `WF-13`, `WF-14`, `WF-15`, `WF-16`)
  - `Tests/Islands/Run-IslandChecks.ps1` -> `5` checks passed (`WF-11`)
  - `Tests/Disasters/Run-DisasterChecks.ps1` -> `8` checks passed (`WF-15`)
  - `Tests/OnlineClient/Run-OnlineClientChecks.ps1` -> `28/28` checks passed (`WF-03`, `WF-04`, `WF-05`, `WF-09`, `WF-19`, `WF-20`, `WF-21`, `WF-22`, `WF-23`)
  - `Tests/Care/Run-CareChecks.ps1` -> `175` assertions passed (`WF-02`, `WF-17`)
  - `Tests/Crafting/Run-CraftingChecks.ps1` -> `14` check groups / `241` assertions passed (`WF-02`)
  - `Tests/Time/Run-TimeChecks.ps1` -> `TimeChecks` (`9` groups / `85` assertions) + `IntegrationChecks` (`34` assertions) passed (`WF-02`, `WF-20`)
- **Group 2 — Backend xUnit Suite (`origin/backend` -> `api/tests/Lumi.Api.Tests`)** — **NOT RUNNABLE IN CURRENT WORKSPACE**:
  - Branch `origin/backend` (`fe9b20ef`, checked out at `..\LumiWorld_backend`) contains **9 test files (`42` `[Fact]` methods)**: `AdminDailyStatsTests.cs` (3), `AdminPageTests.cs` (2), `AdminPlayerTests.cs` (4), `AdminTests.cs` (9), `CardMarketTests.cs` (3), `MarketTests.cs` (11), `ObstacleTests.cs` (4), `RiverTests.cs` (3), `TradeTests.cs` (3) covering `WF-03`, `WF-04`, `WF-13`, `WF-14`, `WF-22`, `WF-23`, `WF-24`, `WF-25`, `WF-26`.
  - **Blockers on this machine / branch**: `origin/backend` does not include `.sln` / `.csproj` files, `LumiApiFactory` / `ApiHelpers` test fixtures, `Auth`/`Saves`/`Worlds`/`Payments` test classes, or `database/migrations/001..004`, and PostgreSQL 18 / `D:\LumiDB` (`lumi_test`) is not installed on this machine (`dotnet test` fails with `MSB1003` / missing project & DB).
- **Group 3 — Unity EditMode & PlayMode (`Assets/Tests/Editor/` & `Tests/Run-UnityTests.ps1`)** — **COMPILED (0 ERRORS), RUNTIME PENDING IN UNITY TEST RUNNER**:
  - `Assets/Tests/Editor/EditModeWorkflowTests.cs` (`6` `[Test]` methods: `TC-01-01/02`, `TC-05-01`, `TC-11-01`, `TC-09-01`, `TC-03-13`)
  - `Assets/Tests/Editor/PlayModeWorkflowTests.cs` (`6` `[UnityTest]` methods using `EnterPlayMode` / `ExitPlayMode`: `TC-01-01`, `TC-05-05/06/12/15`, `TC-17-01/07`, `TC-20-04/06`, `TC-21-01/03/08`)
  - Both `Assembly-CSharp` and `Assembly-CSharp-Editor` compile cleanly via `Tests/Time/Compile-UnitySources.ps1` (`0` errors). Batchmode execution via `Tests/Run-UnityTests.ps1` cannot run while Unity Editor holds the project lock; run inside Unity via `Window -> General -> Test Runner -> EditMode -> Run All`.
- **Manual UI / Browser / Multi-PC Checks**: Drag-and-drop card UI, HUD/modal prompts, Camera transitions, 2-PC cloud sync, VNPay sandbox browser flow.

---

## Workflow Coverage Summary (237 Cases)

| WF | Name | Total TCs | Pure C# Automated TCs (`Tests/`) | Server (`Lumi.Api.Tests`) / Unity Play Mode & Manual | Notes & Spec Gaps |
|---|---|---:|---|---|---|
| **WF-01** | Establish first functional biome | 10 (`TC-01-01`..`10`) | `TC-01-01`, `TC-01-02`, `TC-01-04`, `TC-01-06`, `TC-01-10` (`WorldChecks`) | `TC-01-03`, `TC-01-05`, `TC-01-07`, `TC-01-08` (Play Mode), `TC-01-09` (Server + Play Mode) | Built |
| **WF-02** | Restore creature production with crafted food | 10 (`TC-02-01`..`10`) | `TC-02-01`..`03`, `TC-02-09`..`10` (`CareChecks`), `TC-02-01`, `TC-02-04`..`08` (`CraftingChecks`), `TC-02-06` (`TimeChecks`) | Sickness D6 Planned (not testable on current build) | Built (Sickness Planned) |
| **WF-03** | Trade resources & Creature Cards | 14 (`TC-03-01`..`14`) | `TC-03-01`, `TC-03-09`, `TC-03-10`, `TC-03-13` (`OnlineClientChecks` client escrow, opKeys, inbox dedup) | `TC-03-02`..`07`, `TC-03-11`..`12`, `TC-03-14` (Server API), `TC-03-08` (UI client check) | Iteration 1 client Coins (`BR-24`) |
| **WF-04** | Deliver obstacle to another island | 14 (`TC-04-01`..`14`) | `TC-04-13`, `TC-04-14` (`OnlineClientChecks`) | `TC-04-01`..`07`, `TC-04-09` (Server API), `TC-04-08`, `TC-04-10`..`12` (Play Mode) | `G-04-1`, `G-04-2`, `G-04-3` |
| **WF-05** | Breed two creatures into hybrid offspring | 15 (`TC-05-01`..`15`) | `TC-05-01`..`03`, `TC-05-14` (`OnlineClientChecks`: `BreedingRecipe` & `RollOffspring`) | `TC-05-04`..`12` (Play Mode + Gem API), **Expected-Fail Gaps**: `TC-05-01` (`G-05-7`), `TC-05-13` (`G-05-2`), `TC-05-15` (`G-05-6`) | Partial — gaps documented in Spec §7 |
| **WF-06** | Top up Gems through VNPay | 14 (`TC-06-01`..`14`) | — | `TC-06-01`..`14` (`Lumi.Api.Tests` + VNPay sandbox browser / Play Mode) | Sandbox built |
| **WF-07** | Register account and sign in | 12 (`TC-07-01`..`12`) | — | `TC-07-01`..`12` (`Lumi.Api.Tests` + AuthScreen Play Mode) | Consent/birth year Planned |
| **WF-08** | Start a new game on account | 7 (`TC-08-01`..`07`) | — | `TC-08-01`..`07` (`Lumi.Api.Tests` + MainMenu/SaveSync Play Mode) | `G-08-1` (VN error messages) |
| **WF-09** | Resume island on second computer | 7 (`TC-09-01`..`07`) | `TC-09-01`, `TC-09-02`, `TC-09-03`, `TC-09-04`, `TC-09-06` (`OnlineClientChecks`) | `TC-09-05`, `TC-09-07` (`Lumi.Api.Tests` + 2-client Play Mode) | Built |
| **WF-10** | Expand island with new land | 7 (`TC-10-01`..`07`) | — | `TC-10-01`..`07` (Play Mode / `HexPlacementController`) | Built |
| **WF-11** | Open the Wet Island | 7 (`TC-11-01`..`07`) | `TC-11-01`, `TC-11-02`, `TC-11-03`, `TC-11-04`, `TC-11-05`, `TC-11-07` (`IslandChecks`) | `TC-11-02` habitat condition & `TC-11-06` restart scene check (Play Mode) | `G-11-1` (condition vs 50 Harmony) |
| **WF-12** | Form a biome on the Wet Island | 9 (`TC-12-01`..`09`) | `TC-12-01`..`09` (`WorldChecks`: `WetBiomeFormation` + `IslandPlacementRules`) | Scene prefab/visual swap (Play Mode) | Built |
| **WF-13** | Build connected river surviving save | 8 (`TC-13-01`..`08`) | `TC-13-01`, `TC-13-06`, `TC-13-08` (`WorldChecks`) | `TC-13-02`..`05` (Play Mode placement guards), `TC-13-07` (Server validation) | Scoring simplified (`+3` tile, `+2` biome, `+5` creature) |
| **WF-14** | Grow a settlement into a town | 7 (`TC-14-01`..`07`) | `TC-14-01`, `TC-14-04`, `TC-14-05`, `TC-14-07` (`WorldChecks`) | `TC-14-02`, `TC-14-03` (Play Mode), `TC-14-06` (`Lumi.Api.Tests`) | `G-14-1` (aura visual only) |
| **WF-15** | Recover island from natural disaster | 9 (`TC-15-01`..`09`) | `TC-15-01`, `TC-15-02`, `TC-15-03`, `TC-15-06` (`WorldChecks` & `DisasterChecks`), `TC-15-07` (`DisasterBalance`), `TC-15-09` (clock contract) | `TC-15-04`, `TC-15-05`, `TC-15-08` (Play Mode), **Gap**: `TC-15-09` (`G-15-1` live timers run while closed); `DisasterBalance.cycloneRainThreshold = 4` vs doc `6` | Built |
| **WF-16** | Tame a wild Alpha | 6 (`TC-16-01`..`06`) | `TC-16-01`, `TC-16-02`, `TC-16-03`, `TC-16-04`, `TC-16-05`, `TC-16-06` (`WorldChecks`) | Random choice & UI view checks (Play Mode) | `G-16-1` (Runner + Rhythm) |
| **WF-17** | Raise a creature's quality rank | 8 (`TC-17-01`..`08`) | `TC-17-01`, `TC-17-02`, `TC-17-03`, `TC-17-04`, `TC-17-05`, `TC-17-06`, `TC-17-07`, `TC-17-08` (`CareChecks`) | Confirmation prompt UI (Play Mode) | Full Pure C# coverage (`CreatureCareManager`) |
| **WF-18** | Set up automatic feeding | 8 (`TC-18-01`..`08`) | — | `TC-18-01`..`07` (Play Mode `AutoFeedUI`), **Gap**: `TC-18-08` (`G-18-1` local `PlayerPrefs` per computer; updated to Per-Cluster Granary Post model) | Partial/Local |
| **WF-19** | Buy cards in the Card Shop | 7 (`TC-19-01`..`07`) | `TC-19-01`, `TC-19-02`, `TC-19-03`, `TC-19-04*`, `TC-19-05`, `TC-19-06` (`OnlineClientChecks`) | `TC-19-07` UI qty stepper `[1..99]` (Play Mode) | *Post-spec owner change: `CardShop.CanBuy` checks `price × qty` only (`BR-54` fee check removed) |
| **WF-20** | Fulfil a customer order | 8 (`TC-20-01`..`08`) | `TC-20-01`, `TC-20-04`, `TC-20-06` (`TimeChecks` + `IntegrationChecks`), `TC-20-07`, `TC-20-08` (`OnlineClientChecks`) | `TC-20-02`, `TC-20-03`, `TC-20-05` (Play Mode `OrderBoardUI`) | Built |
| **WF-21** | Claim achievement / milestone reward | 9 (`TC-21-01`..`09`) | `TC-21-01`, `TC-21-02`, `TC-21-03`, `TC-21-04`, `TC-21-08` (`OnlineClientChecks`: `AchievementManager`) | `TC-21-05`, `TC-21-07` (`Lumi.Api.Tests`), `TC-21-06`, `TC-21-09` (Gem retry Play Mode) | `G-21-1` |
| **WF-22** | Share island and visit another player | 10 (`TC-22-01`..`10`) | `TC-22-01`, `TC-22-03`, `TC-22-10` (`OnlineClientChecks`) | `TC-22-02`, `TC-22-04`..`09` (`Lumi.Api.Tests` + World Map Play Mode) | Built |
| **WF-23** | Swap Creature Cards during a visit | 10 (`TC-23-01`..`10`) | `TC-23-01`, `TC-23-03`, `TC-23-08`, `TC-23-10` (`OnlineClientChecks`) | `TC-23-02`, `TC-23-04`..`07`, `TC-23-09` (`Lumi.Api.Tests` + `TradeOfferWindow` Play Mode) | Built |
| **WF-24** | Suspend a rule-breaking player | 7 (`TC-24-01`..`07`) | — | `TC-24-01`..`07` (`Lumi.Api.Tests` + `SessionGuard`) | Built |
| **WF-25** | Tune a game parameter | 8 (`TC-25-01`..`08`) | — | `TC-25-01`..`08` (`Lumi.Api.Tests`) | `G-25-1` |
| **WF-26** | Change a player's role | 6 (`TC-26-01`..`06`) | — | `TC-26-01`..`06` (`Lumi.Api.Tests`) | Built |
