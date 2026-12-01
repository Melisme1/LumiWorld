# LumiWorld – Functional Test Report Summary (`Report5_Test_Report`)

- **Excel/CSV Deliverable:** [Report5_Test_Report.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test_Report.csv) & [Report5_Test Report.xlsx](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test%20Report.xlsx) (structured per `Report5_Test Report.xls`: `Cover`, `TEST CASE LIST`, `TEST STATISTICS`, and all 26 workflow tables `WF-01`–`WF-26` containing **237 Test Cases `TC-01-01`..`TC-26-06`** plus SWP490 §9.3 fields)
- **Main Report:** [Report5_Software_Test_Documentation.md](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Software_Test_Documentation.md)
- **Round 1 Execution Date:** `02/12/2026` (Pure C# Client Suites via [Run-AllChecks.ps1](file:///c:/Users/as/Documents/GitHub/LumiWorld/Tests/Run-AllChecks.ps1) + Unity Test Runner `20/20` tests in `EditModeWorkflowTests`, `PlayModeWorkflowTests`, and `PlayModeUIWorkflowTests`)

## Test Statistics (Round 1)

| No | Module / Workflow | Owner | Passed | Failed | Pending | N/A | Total TCs |
|---:|---|---|---:|---:|---:|---:|---:|
| 1 | `WF-01`: Establish the first functional biome *(Core)* | Đỗ Quang Vinh | 5 | 0 | 5 | 0 | 10 |
| 2 | `WF-02`: Restore creature production with crafted food *(Core)* | Võ Minh Toàn | 10 | 0 | 0 | 0 | 10 |
| 3 | `WF-03`: Trade resources and Creature Cards on the market *(Core)* | Nguyễn Bá Tuấn Anh | 4 | 0 | 10 | 0 | 14 |
| 4 | `WF-04`: Deliver an obstacle to another player's island *(Core)* | Nguyễn Chí Tân | 2 | 0 | 12 | 0 | 14 |
| 5 | `WF-05`: Breed two creatures into a hybrid offspring *(Core)* | Nguyễn Phúc An Khang | 10 | 1 | 4 | 0 | 15 |
| 6 | `WF-06`: Top up Gems through VNPay *(Core)* | To Assign | 0 | 0 | 14 | 0 | 14 |
| 7 | `WF-07`: Register an account and sign in | Nguyễn Bá Tuấn Anh | 1 | 0 | 11 | 0 | 12 |
| 8 | `WF-08`: Start a new game on the account | Nguyễn Bá Tuấn Anh | 1 | 0 | 6 | 0 | 7 |
| 9 | `WF-09`: Resume the island on a second computer | Nguyễn Bá Tuấn Anh | 5 | 0 | 2 | 0 | 7 |
| 10 | `WF-10`: Expand the island with new land | Đỗ Quang Vinh | 0 | 0 | 7 | 0 | 7 |
| 11 | `WF-11`: Open the Wet Island | Đỗ Quang Vinh | 6 | 0 | 1 | 0 | 7 |
| 12 | `WF-12`: Form a biome on the Wet Island | Đỗ Quang Vinh | 9 | 0 | 0 | 0 | 9 |
| 13 | `WF-13`: Build a connected river that survives saving | Đỗ Quang Vinh | 3 | 0 | 5 | 0 | 8 |
| 14 | `WF-14`: Grow a settlement into a town | Đỗ Quang Vinh | 4 | 0 | 3 | 0 | 7 |
| 15 | `WF-15`: Recover the island from a natural disaster | Nguyễn Chí Tân | 5 | 1 | 3 | 0 | 9 |
| 16 | `WF-16`: Tame a wild Alpha | Đỗ Quang Vinh | 6 | 0 | 0 | 0 | 6 |
| 17 | `WF-17`: Raise a creature's quality rank | Võ Minh Toàn | 8 | 0 | 0 | 0 | 8 |
| 18 | `WF-18`: Set up automatic feeding for a biome | Võ Minh Toàn | 4 | 1 | 3 | 0 | 8 |
| 19 | `WF-19`: Buy cards in the Card Shop | Nguyễn Bá Tuấn Anh | 7 | 0 | 0 | 0 | 7 |
| 20 | `WF-20`: Fulfil a customer order | Võ Minh Toan | 7 | 0 | 1 | 0 | 8 |
| 21 | `WF-21`: Claim an achievement or milestone reward | Nguyễn Bá Tuấn Anh | 5 | 0 | 4 | 0 | 9 |
| 22 | `WF-22`: Share an island and visit another player | Nguyễn Chí Tân | 3 | 0 | 7 | 0 | 10 |
| 23 | `WF-23`: Swap Creature Cards directly during a visit | Nguyễn Bá Tuấn Anh | 4 | 0 | 6 | 0 | 10 |
| 24 | `WF-24`: Suspend a rule-breaking player | Admin / Backend | 0 | 0 | 7 | 0 | 7 |
| 25 | `WF-25`: Tune a game parameter | Admin / Backend | 0 | 0 | 8 | 0 | 8 |
| 26 | `WF-26`: Change a player's role | Admin / Backend | 0 | 0 | 6 | 0 | 6 |
| | **Sub total** | | **109** | **3** | **125** | **0** | **237** |

- **Test Execution Coverage:** `112 / 237 = 47.26%`
- **Pass Rate (of Executed Cases):** `109 / 112 = 97.32%`
- **Pass Rate (of Total Planned Cases):** `109 / 237 = 45.99%`

## Next Actions to Reach SWP490 Viva Thresholds (Round 2)
1. Resolve `DEF-05-02` (`TC-05-13`, persist breeding chambers or align SRS), `DEF-15-01` (`G-15-1`), and `DEF-18-01` (`G-18-1`). (`G-05-6` / `TC-05-15` is now fixed and verified Pass in Unity PlayMode.)
2. Automate or run manual PlayMode checks for the remaining 41 client UI / 3D placement cases (plus 84 backend/staging cases).
3. Run `Lumi.Api.Tests` against PostgreSQL 18 (`lumi_test`) on the full backend repo and record Round 2 staging results in [Report5_Test_Report.csv](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Test_Report.csv).
