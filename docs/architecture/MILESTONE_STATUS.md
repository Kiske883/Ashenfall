# Current milestone status

Updated 2026-12-07: **09D.4 CLOSED - OWNER AUTHORIZED**. Final combat acceptance is **8/8 PASS**; manual character level-up/HUD progression and restart persistence of experience, inventory and equipment are explicitly **PASS**. See the [final closure report](MILESTONE_09D_4_FINAL_CLOSURE_REPORT.md). **Milestone 10 - Exploration and Persistent Fog of War** is next proposed, pending owner design approval.


| Milestone | Current status | Evidence / gate |
| --- | --- | --- |
| 09D.3B.3 — Dynamic Equipment & Asynchronous Persistence | **CLOSED — GO WITH DOCUMENTED LIMITATIONS** | [Consolidated final closure](MILESTONE_09D_3B_3_FINAL_CLOSURE_REPORT.md); owner functional and four-scenario latency acceptance, historical live acceptance, final safe regression |
| 09D.3C.1 - Combat balance audit | **COMPLETE - AUDIT** | [Architecture audit](MILESTONE_09D_3C_1_COMBAT_BALANCE_ARCHITECTURE_AUDIT.md) |
| 09D.3C.2 - Combat mechanics | **IMPLEMENTED - SYNTHETICALLY VERIFIED** | [Implementation/evidence](MILESTONE_09D_3C_2_COMBAT_MECHANICS_IMPLEMENTATION_REPORT.md); no database access or publication |
| 09D.3C.3A - Balance CLI/V3 preparation | **IMPLEMENTED - DATABASE-FREE VALIDATION** | [Preparation report](MILESTONE_09D_3C_3A_BALANCE_CLI_PREPARATION_REPORT.md); SQL/tests/runbooks prepared, no database access |
| 09D.3C.3B - PostgreSQL acceptance | **PASS — PHYSICAL SCHEMA INSTALLED** | [Actual acceptance report](MILESTONE_09D_3C_3B_LIVE_ACCEPTANCE_REPORT.md); verified backup, forward/rollback/reapplication, 5/5 live tests, fresh schema/data/receipt preservation; original V2 remained active at that historical stage |
| 09D.3C.3C - Final V3 publication | **CLOSED - GO** | [Final acceptance report](MILESTONE_09D_3C_3C_FINAL_PUBLICATION_ACCEPTANCE_REPORT.md): exact approved publication, receipt replay, cleanup and authenticated HTTP passed; owner closure retained |
| 09D.3C.4 | **CLOSED - OWNER ACCEPTED 2026-12-06** | [Final closure and RPG assessment](MILESTONE_09D_3C_4_FINAL_CLOSURE_AND_RPG_ASSESSMENT.md): owner confirms all C.4B manual tests satisfactory and accepts combat; C.4A/C.4B historical regression evidence and artistic/technical debt retained. No new runtime or DB validation in closure |
| 09D.4 | **CLOSED - OWNER AUTHORIZED 2026-12-07** | [Final closure report](MILESTONE_09D_4_FINAL_CLOSURE_REPORT.md); combat 8/8, manual character level-up/HUD and restart persistence PASS; formal closure explicitly authorized |
| 09D.4.1 | **HARDENING LIVE VALIDATED** | [Historical findings](MILESTONE_09D_4_1_INTEGRITY_HARDENING_AND_ACCEPTANCE_PREPARATION_REPORT.md); [executed live evidence](MILESTONE_09D_4_LIVE_ACCEPTANCE_REPORT.md). Original live gates were superseded by authorized execution |
| 09D.4.2A | **PREFLIGHT / PRIVATE BACKUP EVIDENCE RETAINED** | [Historical backup report](MILESTONE_09D_4_2A_LIVE_PREFLIGHT_AND_BACKUP_REPORT.md); subsequent consolidated authorization and live execution supersede its former operational gates; backup was not overwritten/restored |
| 09D.4.3 | **INVENTORY / EQUIPMENT FUNCTIONALITY OWNER-ACCEPTED INCREMENTALLY** | [UX/balance report](MILESTONE_09D_4_3_INVENTORY_UX_AND_BALANCE_REPORT.md); later acceptance records preserve inventory, equipment XP, gems and loot; balance remains provisional |
| 09D.4.4 | **TECHNICALLY VALIDATED / OWNER MANUAL ACCEPTANCE PASS** | [Palette/progression report](MILESTONE_09D_4_4_VISUAL_READABILITY_AND_PROGRESSION_REPORT.md); owner explicitly confirms character level-up/HUD and restart persistence PASS on 2026-12-07 |
| 09D.4.5 | **OWNER-ACCEPTED** | [Equipment visuals and interaction](MILESTONE_09D_4_5_EQUIPMENT_VISUAL_CONSISTENCY_REPORT.md); icons, gem gestures/colors and visible equipment accepted in subsequent owner feedback |
| 09D.4.6 | **SHIELD / SOCKET UX OWNER-ACCEPTED; OLD SWORD SUPERSEDED** | [Polish report](MILESTONE_09D_4_6_ANIMATION_AND_SOCKET_POLISH_REPORT.md); compact X, native gem gestures, shield and axe preserved |
| 09D.4.7 | **HISTORICAL SWORD ITERATION - SUPERSEDED** | [Quality report](MILESTONE_09D_4_7_SWORD_ANIMATION_QUALITY_REPORT.md); later owner feedback, not geometric assertion counts, determined acceptance |
| 09D.4.8 | **LOCOMOTION OWNER-ACCEPTED; OLD ATTACK SUPERSEDED** | [Edge/locomotion report](MILESTONE_09D_4_8_SWORD_EDGE_AND_LOCOMOTION_REPORT.md); accepted locomotion retained in final integration |
| 09D.4.9 | **ATTACK OWNER-REJECTED; GUARD / LOCOMOTION ACCEPTED** | [Vertical strike report](MILESTONE_09D_4_9_VERTICAL_SWORD_STRIKE_REPORT.md); historical rejection retained, joint-driven workflow replaces the attack |
| 09D.4.10 | **STATIC CANDIDATES OWNER-ACCEPTED** | [Pose review](MILESTONE_09D_4_10_SWORD_KEY_POSE_REVIEW.md); candidate 3 selected, with later raised wind-up refinement |
| 09D.4.11 | **9/10 OWNER-ACCEPTED; WIND-UP SUPERSEDED BY 09D.4.12** | [Animated preview](MILESTONE_09D_4_11_SWORD_ANIMATION_PREVIEW_REPORT.md); full-cycle offline review established the accepted approach |
| 09D.4.12 | **FULLY OWNER-ACCEPTED - DEFINITIVE PROVISIONAL SWORD ANIMATION** | [Final wind-up](MILESTONE_09D_4_12_FINAL_WINDUP_REPORT.md); all five preview criteria accepted before runtime integration |
| 09D.4.13 | **OWNER FINAL GAMEPLAY ACCEPTANCE: 8/8 PASS** | [Shared animation integration and acceptance record](MILESTONE_09D_4_13_APPROVED_SWORD_INTEGRATION_REPORT.md); [closure review](MILESTONE_09D_4_FINAL_CLOSURE_REPORT.md). Parent milestone CLOSED by owner authorization on 2026-12-07 |

The historical 09D.3B.3 closure decision supersedes the previous B.3/B.3A/B.3B milestone NO-GO
conclusions. Those reports remain unchanged as historical evidence. The complete
automated rendered latency harness remains unexecuted; owner acceptance does
not certify its missing quantitative measurements or guarantee 60 FPS.

This is a current status index, not a rewrite of historical reports. Owner acceptance on 2026-12-06 supersedes C.4's pending manual gates. Historical publication and test results are not fresh database or runtime evidence. The quarantined procedure stays quarantined. No further publication, restoration, migration, gameplay feature or proposed milestone execution is authorized by this index.

## Functional RPG roadmap

Prioritize the functional single-player adventure before a major artistic overhaul,
under [Visual Replaceability and Artistic Debt](../../agents/PROJECT_RULES.md).
The [09D.4 final assessment](MILESTONE_09D_4_FINAL_CLOSURE_REPORT.md) supersedes
older statements that its migration, policies and live tests were unexecuted.
Historical reports retain their original execution/approval context.

| Order | Functional scope | Gate |
| --- | --- | --- |
| Accepted foundation | Character/gear persistence, visual inventory, shared session/domain rules, V3 physical combat, approach/cancellation, training/diagnostics and launcher lifetime | 09D.3C.4 CLOSED; bounded prototype scope, not a complete RPG campaign |
| 09D.4 consolidation | Persistent rewards/loot, advanced equipment and item XP, naming/gems, progression HUD, inventory UX, dynamic visuals and approved shared sword animation | CLOSED - OWNER AUTHORIZED 2026-12-07; combat 8/8, level-up/HUD and restart persistence PASS |
| Next proposed: Milestone 10 | Exploration and Persistent Fog of War | Pending owner design approval; no design or implementation started |
| Later functional scope | Character creation/selection and attribute UX; multi-encounter checkpoint/resume and adventure completion; NPCs and bounded quests | Separately scope and authorize; existing persistence is not full adventure save/resume |
| Later artistic scope | Modular imported character/enemy/equipment/environment assets and final presentation | After a functional single-player adventure; isolate documented rig/scene coupling, no major overhaul now |

### Milestone 10 - Exploration and Persistent Fog of War (proposed)

- Unexplored territory remains hidden.
- Previously explored territory remains visible but darkened.
- Current character visibility reveals the surrounding environment.
- Enemies outside current visibility are hidden.
- Exploration progress persists independently per character.
- Gameplay fog of war remains distinct from atmospheric fog.
- Maintain single-player priority and visual replaceability.

This records intended scope only. No algorithm, storage schema, migration,
rendering design or implementation is selected. Milestone 09D.4 is CLOSED as of
2026-12-07. The owner retains all Git consolidation. Milestone 10 awaits owner
design approval and has not started.
