# LumiWorld – Functional Test Report Summary (`Report5_Test_Report` v1.3)

- **Live Google Sheet Deliverable:** [Report5_Test Report](https://docs.google.com/spreadsheets/d/1_OU6rnF84oD2qyJINlOaayxolIAIKFMWUxXHK3bAjHs/edit) (`v1.3`, `311` Test Cases across `WF-01..WF-26` and `BE-01..BE-04`)
- **Main Report:** [Report5_Software_Test_Documentation.md](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/Report5_Software_Test_Documentation.md) · [SWP490_FA26SE18_Report5_SoftwareTestDocumentation.docx](file:///c:/Users/as/Documents/GitHub/LumiWorld/Documentation/SWP490_FA26SE18_Report5_SoftwareTestDocumentation.docx)
- **Round 2 Verification Date:** `08/12/2026`
  - **Client Pure C#:** [Run-AllChecks.ps1](file:///c:/Users/as/Documents/GitHub/LumiWorld/Tests/Run-AllChecks.ps1) — **`7/7` suites PASS**
  - **Client Unity Test Runner:** [EditMode.xml](file:///c:/Users/as/Documents/GitHub/LumiWorld/Temp/UnityTestResults/EditMode.xml) — **`43/43` Passed, `0` Failed**
  - **Backend & DB (`D:\Lumi` / `D:\LumiDB` migrations `001–018`, teammate report):** `Lumi.Api.Tests` `104/104` + `db_checks.sh` `18/18` PASS (re-run on team PC PostgreSQL 18 queued pre-Defense)

## Test Statistics (v1.3, 08/12/2026)

| No | Module / Workflow | Passed | Failed | Pending | N/A | Total TCs |
|---:|---|---:|---:|---:|---:|---:|
| 1 | `WF-01`: Establish the first functional biome | 8 | 0 | 2 | 0 | 10 |
| 2 | `WF-02`: Restore creature production with crafted food | 13 | 0 | 0 | 0 | 13 |
| 3 | `WF-03`: Trade resources and Creature Cards on the market | 14 | 0 | 0 | 0 | 14 |
| 4 | `WF-04`: Deliver an obstacle to another player's island | 11 | 0 | 3 | 0 | 14 |
| 5 | `WF-05`: Breed two creatures into a hybrid offspring | 13 | 0 | 5 | 0 | 18 |
| 6 | `WF-06`: Top up Gems through VNPay | 9 | 0 | 5 | 0 | 14 |
| 7 | `WF-07`: Register an account and sign in | 8 | 0 | 4 | 0 | 12 |
| 8 | `WF-08`: Start a new game on the account | 2 | 0 | 5 | 0 | 7 |
| 9 | `WF-09`: Resume the island on a second computer | 7 | 0 | 0 | 0 | 7 |
| 10 | `WF-10`: Expand the island with new land | 6 | 0 | 1 | 0 | 7 |
| 11 | `WF-11`: Open the Wet Island | 6 | 0 | 1 | 0 | 7 |
| 12 | `WF-12`: Form a biome on the Wet Island | 9 | 0 | 0 | 0 | 9 |
| 13 | `WF-13`: Build a connected river that survives saving | 8 | 0 | 0 | 0 | 8 |
| 14 | `WF-14`: Grow a settlement into a town | 7 | 0 | 0 | 0 | 7 |
| 15 | `WF-15`: Recover the island from a natural disaster | 9 | 0 | 0 | 0 | 9 |
| 16 | `WF-16`: Tame a wild Alpha | 6 | 0 | 0 | 0 | 6 |
| 17 | `WF-17`: Raise a creature's quality rank | 10 | 0 | 1 | 0 | 11 |
| 18 | `WF-18`: Set up automatic feeding for a biome | 8 | 0 | 1 | 0 | 9 |
| 19 | `WF-19`: Buy cards in the Card Shop | 7 | 0 | 1 | 0 | 8 |
| 20 | `WF-20`: Fulfil a customer order | 8 | 0 | 1 | 0 | 9 |
| 21 | `WF-21`: Claim an achievement or milestone reward | 7 | 0 | 2 | 0 | 9 |
| 22 | `WF-22`: Share an island and visit another player | 6 | 0 | 4 | 0 | 10 |
| 23 | `WF-23`: Swap Creature Cards directly during a visit | 9 | 0 | 1 | 0 | 10 |
| 24 | `WF-24`: Suspend a rule-breaking player | 6 | 0 | 1 | 0 | 7 |
| 25 | `WF-25`: Tune a game parameter | 8 | 0 | 0 | 0 | 8 |
| 26 | `WF-26`: Change a player's role | 6 | 0 | 0 | 0 | 6 |
| 27 | `BE-01`: Server platform, cloud save, world sharing & inbox API | 17 | 0 | 0 | 0 | 17 |
| 28 | `BE-02`: Leaderboards, admin statistics & `/admin` web page | 16 | 0 | 0 | 0 | 16 |
| 29 | `BE-03`: Gem wallet, payment server & market rules | 11 | 0 | 0 | 0 | 11 |
| 30 | `BE-04`: Database integrity, roles & migrations (`001–018`) | 18 | 0 | 0 | 0 | 18 |
| | **Sub total** | **273** | **0** | **38** | **0** | **311** |

- **Test Execution Coverage:** `273 / 311 = 87.78%`
- **Test Successful Coverage (of Total):** `273 / 311 = 87.78%`
- **Pass Rate (of Executed Cases):** `273 / 273 = 100.00%`

## Closed Defects & Remaining Pre-Defense Actions
1. **All 6 tracked client product defects are verified Closed (`08/12/2026`):** `G-05-6` (`TC-05-15`), `G-05-7` (`TC-05-01`), `DEF-15-01` (`TC-15-09`), `DEF-18-01` (`TC-18-08`), `DEF-05-02` (`TC-05-13`), and `DEF-08-01` (`TC-08-03`).
2. **Remaining 38 Pending TCs (`Issues List`):** Live Staging E2E (2-PC sync, VNPay Sandbox browser flow), manual PlayMode interactions, plus NFR-04 FPS profiling / NFR-06 latency logs / Playtest & PostgreSQL 18 team PC re-run.
