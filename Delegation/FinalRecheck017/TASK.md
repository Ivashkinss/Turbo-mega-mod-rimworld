# FinalRecheck017 — перепроверка перед выпуском 0.17

kind: accept (read-only) · assignee: codex · запускать после сброса лимита Codex (вт 24.11). Antigravity выключен; AtomicityFix и TrafficInteractionFix доделал Claude, отдельных REPORT.md от Antigravity нет — смотри коммиты.

Твои прошлые отказы: `Tools/Build/CodexFixesRecheck/REPORT.md`, `Tools/Build/CodexTrafficInteractionReview/REPORT.md`.

## Что смотреть (коммиты на main)
1. **Ранние правки Claude (22.11), кратко:**
   - SaveHygiene — удаление только null/Discarded (`Source/SaveHygiene.cs`).
   - Легендарки — резерв не снимается при сверке, уничтожается только при найденном другом живом экземпляре (`Source/LegendaryItems.cs`).
   - Именные вещи — у пешки игрока ничего не уничтожается (`Source/SignatureGear.cs:405–490`).
   - Промежуточный сейв `recordVersion=1` без `signatureGearApplied` в релизы не попадал; Claude считает риск неактуальным — возрази, если не согласен.
2. **AtomicityFix** (`7846ec3`; черновик Antigravity + правки Claude), по твоим P1:
   - кольт: заряды после подтверждённого списания, откат счётчика (`EquipmentSlots.cs`, `JobDriver_ReloadColt`);
   - серебро миссии: аудит убран из `ExposeData`, только из тика; держатель гарантирован в `finally` (`OutpostCaravanLogistics.cs` ~2560–2730, `StoryPaymentLimbo.cs`). Claude поправил случай слияния стопки на карте (уничтоженная стопка больше не кладётся в инвентарь);
   - вложенный SplitOff — стек кадров по исходной стопке (`StoryPayment.cs`);
   - откат пешки — сохраняемый `StoryPawnTransferManager` (WorldComponent), повтор из тика (`StoryPawnTransfer.cs`);
   - слоты — откат по факту; Claude: возврат модуля только если он реально уничтожен;
   - модуль за попадание — область «экземпляр оружия» с finalizer, без подбора по Def; Claude добавил отдельную область на `Bullet.Impact` (он зовёт `base.Impact` до урона).
3. **TrafficInteractionFix** (`7846ec3`, `Source/WorldTrafficInteraction.cs`), твои пять P1: атака проверяет всё до изменений (перемирие через `StoryRelationRestorer.HasPendingBackupForFaction`, дипломатия через `CanChangeGoodwillFor`, свободный тайл), бой только при фактической враждебности, маршрут удаляется после спавна, при сбое — откат (`RestoreAfterFailedAttack`); торговля — серебро миссии исключено, передачи с возвратом в исходный контейнер и откатом пешек/фракции, `GiveThing` не используется, префикс `TradeDeal.TryExecute` отменяет устаревшую сделку. Не проверено пробой: перемирие и «нет свободного тайла» (только кодом).
4. **Новое, высокий риск:**
   - Рейды и визиты на технике (`Source/VehicleRaids.cs`, Neon 60): экипаж/WorldPawns, уничтожение машины при отъезде, очки рейда, торговец в грузовике, сохранение посреди рейда.
   - Телепорты Института (`c85218c`, `Source/InstituteRelay_*.cs`, Neon 62): спаун/деспаун при рейде и отходе, похищение (`TickAbductions`), мировой прыжок площадки (списание ровно одного компонента, вещи с площадки летят с отрядом), прыжки караванов Института в `WorldTraffic.ProcessRoutes` (`relayJumpAt`, маршрут не удаляется).
   - 30 событий фракций (`ff2b1b2`, `Source/FactionEvents_A.cs`, `_B.cs`, Neon 61): атомарность серебра/предметов/пешек в кнопках писем.

5. **SaveHygiene, отступление от твоего правила (`f74e9df`).** Только null/Discarded оставляло в журнале отношений (`Find.RelationshipRecords`) ссылку на пешку, которую никто не сохраняет → при загрузке «Could not resolve reference», падал StoryEngine reload. Добавлен `IsCertainlyUnsaved`: удаляется ссылка, только если у пешки нет `ParentHolder`, она не заспавнена, не мировая пешка, не зарезервирована квестом (`QuestUtility.IsReservedByQuestOrQuestBeingGenerated`) и не в списках похищенных. Проверь, нет ли ещё места, где живая пешка сохраняется глубоко без держателя.
6. **Нестабильные пробы на итоговой DLL** (каждая зелёная при повторе): Legendary, VehicleRaid (`visitTradeSessionOpened` — вероятно, переговорщик выбит рейдом), StoryEngine reload (`ChoiceAppliedOnceAfterLoad`: +17 вместо +15 — откуда +2 к отношениям с Небесами, не выяснено).

Вердикт по каждому пункту: ПРИНЯТЬ / НЕ ПРИНИМАТЬ (P1 со сценарием и минимальной правкой). Если всё принято — напиши «0.17 можно выпускать». `Tools/Build/CodexFinalRecheck017/REPORT.md`. Код не менять.
