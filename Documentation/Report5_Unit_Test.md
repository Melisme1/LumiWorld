# LumiWorld – Unit Test Documentation Summary (`Report5_Unit_Test`)

- **Excel/CSV Deliverable:** [Report5_Unit_Test.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Unit_Test.csv) (structured per `Report5_Unit Test.xls`: `Cover`, `Function List`, `UNIT TEST REPORT`, and 20 Function Detail matrices `FN-01`..`FN-20`)
- **Main Report:** [Report5_Software_Test_Documentation.md](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Software_Test_Documentation.md)
- **Baseline:** Branch `MapBuilding` (commit `5d8d6aa6`), `Tests/Run-AllChecks.ps1` executed on `02/12/2026`
- **Norm:** `15` test cases / KLOC

## Unit Test Report Summary

| No | Function Code | Class / Module | LOC | Owner | Workflow | Passed | Failed | Untested | N | A | B | Total TCs | Status |
|---:|---|---|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| 1 | `FN-01` | `HexCoordinates` / `HexMetrics` | 164 | Đỗ Quang Vinh | `WF-01` | 3 | 0 | 0 | 1 | 1 | 1 | 3 | Pass (`WorldChecks`) |
| 2 | `FN-02` | `SettlementClusterCalculator` | 164 | Đỗ Quang Vinh | `WF-14` | 4 | 0 | 0 | 2 | 1 | 1 | 4 | Pass (`WorldChecks`) |
| 3 | `FN-03` | `BiomeBuffCalculator` | 390 | Đỗ Quang Vinh | `WF-14`, `WF-13` | 4 | 0 | 0 | 2 | 1 | 1 | 4 | Pass (`WorldChecks`) |
| 4 | `FN-04` | `HabitatRuntimeManager` / `WetBiome` | 346 | Đỗ Quang Vinh | `WF-01`, `WF-12` | 6 | 0 | 0 | 2 | 3 | 1 | 6 | Pass (`WorldChecks`) |
| 5 | `FN-05` | `RiverAutoTileSolver` | 317 | Đỗ Quang Vinh | `WF-13` | 4 | 0 | 0 | 2 | 1 | 1 | 4 | Pass (`WorldChecks`) |
| 6 | `FN-06` | `GameClock` / `TimerService` | 223 | Võ Minh Toàn | `WF-02`, `WF-20` | 6 | 0 | 0 | 3 | 1 | 2 | 6 | Pass (`TimeChecks`) |
| 7 | `FN-07` | `CreatureCareService` / `CreatureFoodTransferService` | 252 | Võ Minh Toàn | `WF-02` | 6 | 0 | 0 | 3 | 2 | 1 | 6 | Pass (`CareChecks`) |
| 8 | `FN-08` | `ResourceCollectionService` | 103 | Võ Minh Toàn | `WF-02` | 3 | 0 | 0 | 1 | 1 | 1 | 3 | Pass (`CareChecks`) |
| 9 | `FN-09` | `CraftingQueueSystem` / `CraftingCalculator` | 601 | Võ Minh Toàn | `WF-02` | 6 | 0 | 0 | 2 | 3 | 1 | 6 | Pass (`CraftingChecks`) |
| 10 | `FN-10` | `CreatureCareManager` | 235 | Võ Minh Toàn | `WF-17` | 7 | 0 | 0 | 2 | 3 | 2 | 7 | Pass (`CareChecks`) |
| 11 | `FN-11` | `MarketRules` (`Lumi.Api`) | 84 | Nguyễn Bá Tuấn Anh | `WF-03` | 0 | 0 | 4 | 1 | 2 | 1 | 4 | Pending (`Lumi.Api.Tests` DB) |
| 12 | `FN-12` | `CardLockManager` / `CardTradeIds` | 250 | Nguyễn Bá Tuấn Anh | `WF-03`, `WF-05`, `WF-23` | 5 | 0 | 0 | 4 | 1 | 0 | 5 | Pass (`OnlineClientChecks`) |
| 13 | `FN-13` | `LocalWorldSaveStore` | 121 | Nguyễn Bá Tuấn Anh | `WF-09` | 5 | 0 | 0 | 2 | 2 | 1 | 5 | Pass (`OnlineClientChecks`) |
| 14 | `FN-14` | `DisasterBalance` / `DisasterCatalog` | 503 | Nguyễn Chí Tân | `WF-04`, `WF-15` | 6 | 0 | 0 | 3 | 2 | 1 | 6 | Pass (`DisasterChecks`; live `G-15-1` tracked) |
| 15 | `FN-15` | `SnapshotPlacement` / `WorldMapLayout` | 155 | Nguyễn Chí Tân | `WF-22`, `WF-04` | 3 | 0 | 0 | 1 | 1 | 1 | 3 | Pass (`OnlineClientChecks`) |
| 16 | `FN-16` | `IslandAccessService` | 79 | Đỗ Quang Vinh | `WF-11` | 5 | 0 | 0 | 1 | 3 | 1 | 5 | Pass (`IslandChecks`) |
| 17 | `FN-17` | `BreedingRecipe` / `BreedingManager` | 302 | Nguyễn Phúc An Khang | `WF-05` | 4 | 0 | 3 | 4 | 2 | 1 | 7 | 4 Pass (`OnlineClientChecks`), 3 PlayMode Pending (`G-05-6` fixed in code) |
| 18 | `FN-18` | `RhythmMinigameEngine` / `RunnerMinigameEngine` | 766 | Đỗ Quang Vinh | `WF-16` | 6 | 0 | 0 | 2 | 2 | 2 | 6 | Pass (`WorldChecks`) |
| 19 | `FN-19` | `CardShop` / `NpcMerchant` | 320 | Nguyễn Bá Tuấn Anh | `WF-19`, `WF-20` | 6 | 0 | 0 | 2 | 3 | 1 | 6 | Pass (`OnlineClientChecks`) |
| 20 | `FN-20` | `AchievementManager` | 792 | Nguyễn Bá Tuấn Anh | `WF-21` | 4 | 0 | 0 | 2 | 2 | 0 | 4 | Pass (`OnlineClientChecks`) |
| | **Total** | | **6,067** | | | **93** | **0** | **7** | **42** | **37** | **21** | **100** | **Cov: 93% · SuccCov: 93%** |

## Notes on Recent Client Fix
- `G-05-6` (`FN-17` / `UTCID07` / `TC-05-15`): Fixed in [CreationLabUI.cs](file:///c:/Users/as/Documents/GitHub/LumiWorld/Assets/Project/Script/Breeding/CreationLabUI.cs#L3048-L3066) so `wallet.TrySpend(fee, CoinReason.PlacementFee)` runs only after `BreedingManager.StartBreeding` returns `true`; PlayMode verification added in [PlayModeWorkflowTests.cs](file:///c:/Users/as/Documents/GitHub/LumiWorld/Assets/Tests/Editor/PlayModeWorkflowTests.cs) (`TC_05_15_ConfirmBreedDoesNotChargeFeeWhenStartFails_PlayMode`), awaiting execution in Unity Test Runner.
