# IamgriBetter · журнал разработки

Перед задачей прочитать последнюю запись. После блока правок записать дату и время, автора, изменённые файлы, результат сборки Release и оставшиеся проверки. Чужие изменения сохранять, если для корректировки нет явной причины.

## 2026-12-09 · [Codex] · 2.0.3, переговоры и кнопки меню

- В письме после согласования трансферной цены поля зарплаты и срока получают ввод, пока активно окно предложения. Проверено на покупке игрока другого клуба. В предложении сохранились 19 месяцев и зарплата 35 000.
- Восстановлены ссылки на выход из настроек и список наблюдения в скаутинге. После отклонения предложения игра вернулась в главное меню. В скаутинге проверен переход из списка игроков в «Списки» и обратно.
- В диалоге слота сохранения кнопки вызывают актуальные методы подтверждения и отмены. В тестовом профиле каждый обработчик сработал один раз.
- Release собран с interop до и после патча игры. Игровые проверки выполнены на отдельной копии с iamgri 4.1.1.

## 2026-12-07 · [Codex] · 2.0.0-rc.2, установщик и зависание VRS
- `StartupRatings.cs`: на сейве тестера 36158 воспроизведён повторный принудительный пересчёт VRS при пустом завершённом результате. Исправлены запуск миграции один раз, принятие `_computed` без требования положительных ростеров и отсутствие блокировки нативных инвайтов во время прогрева. Переходы 27→28→29→30 ноября выполнены в изолированной копии; автосохранение 28 ноября записано.
- `TesterPlayers.cs`: 17 новых тестеров (всего 34), включая mira с высоким IGL на создании; Support; случайный потенциал; восстановление ошибочной шкалы 0–1; запрет вставки во время managed Day.Running. Действующие нормальные характеристики не перебрасываются.
- `MenuPresentation.cs`: убрана надпись dev-build. `DayHangDiagnostics.cs`: только диагностика долгих вызовов, без прерывания симуляции.
- Подготовлены исходники установщика Inno Setup: RU/EN, детектор зависимостей, опциональная переустановка, резервные копии, сохранение конфигов/карьер, необязательный ярлык Steam и предоставленный логотип.
- Release: 0 ошибок, 78 предупреждений. 34 тестера, AI PhotoKey, роли, диапазон и стабильность характеристик, RU/EN-контракт и опции карьеры прошли проверку. Результаты финальной проверки инсталлятора и перезагрузки сейва — в release-verification.txt пакета.
## 2026-12-07 · [Codex] · тестерский кандидат из src_2_0
- Завершена сборка последних правок Antigravity: `PlayerStickers.cs` использует `Grades()` и `LocaleCulture`, исправлены 5 ошибок незавершённой локализации.
- `IamgriBetter.csproj`: добавлен параметр `GameDir`, пути зависимостей доступны через `-p:GameDir=...` для передачи исходников.
- Сохранены новые `ModLocale`, перевод `ContractTransferPeriod` и опция `CompatriotsOnly` с сохранением в карьерных настройках.
- Release, TesterBuild=false: 0 ошибок, 78 предупреждений. В изолированной копии игры пройдены загрузка 56447 до Home, запись автосохранения, RU/EN и перевод 8 абзацев на UI-фикстуре, правила гражданства и обратная совместимость формата опций. Активации нет.
- Визуальный мастер новой карьеры, реальные трансферы/аренды, повторное открытие разных карьер (generation 2+), сеть VRS и сезонный прогон остаются в тестерском чек-листе. Основная установленная DLL не заменялась.
## 2026-12-07, 14:18 МСК · [VANTA]
- **Файлы**: `History/InvitationCalendarRecovery.cs`, `History/ClubStripRecovery.cs`, `History/MarketPerformance.cs`, `ThirdPlace/Plugin.cs`, `ThirdPlace/PostMatchPatch.cs`, `History/CareerClicks.cs`, `History/InventoryShop.cs`, `History/InventoryMarketLots.cs`, `History/InboxTaskRecovery.cs`, `History/ProfileEnhancements.cs`
- **Что сделано**:
  - **Перезагрузка ядра (generation 2+) и переключение карьер**:
    - `InvitationCalendarRecovery.cs`: убран IL-транспайлер `Invites.Events` (приводил к `invites: Entry point was not found.` и `[Better/Invitation] Sequence contains no matching element` после перезагрузки ядра); замена через префикс/финализатор на `Invites.Process` и `HomeData.OfYear`.
    - `ThirdPlace/Plugin.cs` и `PostMatchPatch.cs`: убран патч на `PostMatch.Load` (вызывал `post-match: mvp: Entry point was not found.` после перезагрузки); перенесено обновление текста стадии в `PostMatchPatch.PlaceCup_Prefix`.
    - `ClubStripRecovery.cs`: убран IL-транспайлер `ClubPage.FillStrip`, расширен `KeepPageLoading` на любое исключение, чтобы страница клуба и полоса трофеев команды не обрывались после смены карьеры/перезагрузки.
    - `MarketPerformance.cs`: убран IL-транспайлер `TourData.Resolve`; кеширование чтений турниров при сканировании перенесено в префикс/постфикс `ChunkedStorage<DataTournaments,DataTournament>.Get`.
  - **Магазин и торговая площадка (`InventoryShop` / `CareerClicks`)**:
    - `CareerClicks.cs`: добавлены `Forget(IntPtr / IEnumerable<IntPtr>)` и очистка `bound`/`pending` при `Attach`, чтобы переиспользованные Unity-указатели кнопок не блокировались в `SkinClick`.
    - `InventoryShop.cs` и `InventoryMarketLots.cs`: полный сброс состояния магазина (`marketStock`, `cart`, `cartOwner`, `gridClicks`, `rightClicks`, `stockDay`, `issueLogos`, `ClearMarketPriceChart`) в `Attach` и при смене карьеры/сохранения; проверка смены операционного бюджета/карьеры в `Tick()`; убраны тихие `return` в `Buy` и `PurchaseLots` при расхождении `expectedBalance` или переходе дня (теперь выполняется проверка актуального бюджета и вывод статуса).
  - **Кнопка «Сыграть матч» -> пустая «Почта» (`InboxTaskRecovery.cs`)**:
    - Добавлен `History/InboxTaskRecovery.cs` (`DayTasks.GoToFirst`, `DayTasks.Tick`, `InboxPage.Tick`): при застрявшей фантомной задаче `_emailTaskView` без активного письма (`DataEmails.GetActive() == null`) синхронизирует `DayTaskVC.OnEmailMessage()` / `CheckContinueButtonState()`; если активное письмо существует, но скрыто поиском, вкладкой «Отправленные/Все» или находится на 2+ странице пагинации, сбрасывает фильтр и открывает письмо через `ShowPageOf` / `ClickEmail` с обновлением `InboxPage`.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 12:04 МСК · [VANTA]
- **Файлы**: `History/WinterSnowOverlay.cs`, `History/CareerSettings.cs`, `History/TesterPlayers.cs`, `BetterPlugin.cs`
- **Что сделано**:
  - `WinterSnowOverlay.cs` + `CareerSettings.cs` + `BetterPlugin.cs`: добавлен плавный зимний снегопад (58 неблокирующих клики снежинок с мягкой радиальной текстурой, разным параллаксом и покачиванием) в главном меню и меню карьеры; автоматически скрывается при загрузке, быстром пропуске дней и в сцене/симуляции матчей. В карточку настроек мода добавлена галка `«Зимний снег в меню»` (`Appearance.WinterSnow`, включено по умолчанию).
  - `TesterPlayers.cs`: ник тестера `w666` заменён на `ErikmiT` с безопасной миграцией существующего `bone-tester-w666` без дубликатов.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 11:36 МСК · [VANTA]
- **Файлы**: `History/ReportConsistency.cs`
- **Что сделано**: Убраны Harmony-патчи с методов `Calendar.Plan` и `Calendar.Majors` в `EMSkinCore` — при перезагрузке ядра (generation 2+, например после выхода в главное меню и старта новой карьеры за FURIA) обёртка `DMD<Calendar::Plan>` падала с `EntryPointNotFoundException` в `IEnumerable<Slot>.GetEnumerator()`, срывая подмену календаря 2026 года на сетку `calendar_t1.csv` (`BLAST Open Porto`/`ESL Pro League`/`IEM Kraków` оставались в сбитом базовом виде из `.emdb`). Теперь `ReportConsistency` обновляет `_majors[2026]`, `_plans[2026]` и `_pending` напрямую без перекомпиляции `Calendar.Plan` (через `Sanitize2026Plan` и низкоприоритетный префикс на `TournamentEngine.CreateSchedule`).
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 11:27 МСК · [VANTA]
- **Файлы**: `History/TesterPlayers.cs`
- **Что сделано**: Обновлён профиль `t3trv3drv` в реестре тестеров (`Stepan Shirokov`, `17`, `Russia`, роль `IGL AWPer`); в `EnsureRandomizedAttributes` и `Repair` добавлена поддержка комбинированной роли `IGL AWPer` (`PlayerMainRole.AWPer` + `IsIGL = true` и профильные атрибуты обоих направлений), а также синхронизация имени/страны/возраста.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 11:20 МСК · [VANTA]
- **Файлы**: `History/FlagRecovery.cs`, `History/FaceitCountryNames.cs`, `History/ProfileEnhancements.cs`, `GrandSlam/Plugin.cs`, `GrandSlam/ResultRecovery.cs`, `GrandSlam/GrandSlamPanel.cs`
- **Что сделано**:
  - `FlagRecovery.cs` + `FaceitCountryNames.cs`: добавлен встроенный спрайт флага Таджикистана (`192x128`, pinned `GCHandle`, `HideFlags.DontUnloadUnusedAsset`), постфиксы на `ImageLoader.Init(..., ImageLoaderType.FLAG, ...)` и `Flags.Init(...)` + очистка кешей `LogoKit._cache`/`ImageLoader.RecordedSprites` и маппинг `"Tajikistan"`/`"TJK"`/`"TJ"` в `"Таджикистан"` — исправляет подстановку флага США для Таджикистана (включая `t3trv3drv`).
  - `GrandSlam` (`Plugin.cs`, `ResultRecovery.cs`, `GrandSlamPanel.cs`): добавлен общий классификатор `TryDescribe` / `TryClassifyLegacy`, который при `Calendar.EventOf(t) == null` (например, в сохранениях на старой сетке БД 2026 года с `ESL Pro League`, `IEM Dallas`, `IEM Kraków`) корректно определяет зачётные IEM/ESL Pro League турниры и их категорию (`Championship` / `Masters`) напрямую по `Tier`, `LogoKey` и названию.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 09:55 МСК · [VANTA]
- **Файлы**: `History/VrsFeed.cs`, `History/VrsDatabaseRefresh.cs`
- **Что сделано**:
  - `VrsFeed.cs`: `ParseHltvRange` теперь удаляет markdown-изображения Jina (`![...](...)`) перед разбором строк команд (устранена причина, по которой Jina-ответ HLTV на `2026-12-07` с 369 командами не проходил `HltvRow`). В `Download` добавлен последовательный перебор последних 7 дней (`offset = 0..6`, таймауты по шагам) с живым колбэком статуса, если сегодняшняя дата ещё не опубликована или недоступна.
  - `VrsDatabaseRefresh.cs`: при откате на прошлую дату `Tick()` явно сообщает пользователю, что база за сегодняшнее число пока недоступна и собирается/уже используется актуальный снимок за найденную дату; ручная вставка (`Paste`) также принимает страницы HLTV за последние 7 дней.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 09:30 МСК · [VANTA]
- **Файлы**: `History/InventoryCatalog.cs`
- **Что сделано**: Убраны упоминания/идентификаторы и имя бандла `recast-inventory.zip` (переименован в `better-inventory.zip`, поля/методы/сообщения переведены на `CatalogPackName` / `catalogPack` / `ReadInventoryCatalog`). Полный перепакованный архив для тестеров (`bONE Better 2.0-fixed.zip`) очищен от прежнего имени и укомплектован полным составом мода (`IamgriBetter.dll`, `better-inventory.zip`, `config/eligible_slots.csv`, `emskin/trophies/*.png`, `emskin/skill_level_1..10.png`, `emskin/challenger.png`, `config/bONE-PlayerTeamHistory.csv`, `config/bONE-PlayerTeamHistory-credits.txt`).
- **Сборка и артефакты**: `Release`, `TesterBuild=false`.

## 2026-12-07, 09:22 МСК · [VANTA]
- **Файлы**: `History/ProfileRecovery.cs`, `History/QualifierSchedule.cs`, `History/QualifierResults.cs`, `History/FaceitLadderEngine.cs`, `History/FaceitDetails.cs`, `History/FaceitLeaderboardUi.cs`, `History/FaceitScouting.cs`, `Resources/faceit-badges/*.png`
- **Что сделано**:
  - `ProfileRecovery.cs`: на `TrainingTab.Teardown` повешен постфикс `TrainingCleared`, очищающий `_monthLabels` после разрушения `_root` (EMSkinCore забывал очистить этот список в `Teardown`, из-за чего после возврата с матча `FillChart` падал с `MissingReferenceException`, оставляя фиолетовый прямоугольник `_chartLine` и неразмещённую панель тренировок справа).
  - `QualifierSchedule.cs` и `QualifierResults.cs`: добавлены `KeepStageOpen` (`Stage.IsFinished` постфикс), `SkipMissingNextRoundByes` (`Stage.ProcessByes`), `HasRoundForMatches` (`Stage.CreateCurrentRoundMatches`) и поиск активного раунда `FindPendingRound` — закрытые квалификации `q-ko16-4` доигрывают оба раунда (`8 + 4 = 12` матчей) без досрочного `Finish()` на Раунде 16 и без `KeyNotFoundException` (`'1'`/`'2'`).
  - `FaceitLadderEngine.cs`: исправлен вызов `SimulateLobby` в `PlayerGame` (`strengthReady: false` вместо `true`), чтобы повторная симуляция в UI считала `FaceitCombatStrength` тем же способом, что и `AdvanceLadder` — устраняет расхождение знака ELO (`+27 Elo` при поражении).
  - `FaceitDetails.cs`, `FaceitLeaderboardUi.cs`, `FaceitScouting.cs`, `Resources/faceit-badges`: встроены `skill_level_1..10.png` и `challenger.png` как фолбек-ресурсы и в архив для тестеров, переведены текстуры на pinned `LoadRawTextureData(..., IntPtr, len)` + `LadderArtAlive` + `HideFlags.DontUnloadUnusedAsset` для `mapIcons`, `badgeIcons` и `localLevels` — убраны белые квадраты иконки карты и уровней FACEIT.
- **Сборка и артефакты**: `Release`, `TesterBuild=false`, `bONE Better 2.0-fixed.zip`.
- **Проверки**: Проверено вживую на `Save\91673` до `2027-08-12`: `KeyNotFoundException`/`NullReferenceException` = `0`, `PGL Barcelona 2027 Closed Qualifier` сыграл все `12` матчей.

## 2026-12-07, 08:43 МСК · [VANTA]
- **Файлы**: `History/CareerSpeedOptimizer.cs`, `History/ProfileEnhancements.cs`, `History/TransferCalculationCache.cs`, `History/TournamentRoster.cs`, `History/BatchDayPace.cs`
- **Что сделано**:
  - `CareerSpeedOptimizer.cs` и `ProfileEnhancements.cs`: добавлен O(1)-индекс `NegotiationIndex` для `DataOffers.HasActiveNegotiations`, `AiMarketRules.HasActiveNegotiations` и `HasActiveNegotiationsForUser` (с 100-вызовной перекрёстной проверкой и откатом при несовпадении); добавлен фоновый парсер `MapPools.LoadKept` на `ReadOnlySpan<char>` с сохранением пустых `Done`-ивентов и отложенной предзагрузкой кэша; увеличен бюджет `PlayerStatsData.Tick` (`5 -> 150 мс` до завершения прогрева на загрузочном экране, чтобы не фризить после `home: loaded`).
  - `TransferCalculationCache.cs`: добавлена предфильтрация `eligibleTeams` в `ListedSales.PickTimed` при `why == null` (до перебора игроков), мемоизация `RoleStars.Of(DataPlayer)`, `HomeData.Today()`, `AiIdentity.Takes(DataPlayer, DataTeam)` и 1-слотовый кэш `AiSight.StarsError` внутри `Active()`.
  - `TournamentRoster.cs`: кешированы `cachedUserTeamPtr` / `cachedTeamTick` / `cachedTeamId` / `cachedAcademyId` в `Preparing`, чтобы не запрашивать `GetAcademyTeam()` на каждом из 40–97 ИИ-матчей в день.
  - `BatchDayPace.cs`: добавлены отладочные хуки профилировки (`LogDayTimings` по умолчанию `false`) с исключением `PlayerGeneration` / struct-аргументов IL2CPP, вызывающих ошибки трамплина.
- **Сборка и артефакты**: см. итоговую верификацию сборки Release и `bONE Better 2.0-fixed.zip`.
- **Проверки**: Проверено вживую на 8-месячном сейве `Save\91673` (`2027-08-01 -> 2027-08-08`, как с `LogDayTimings = true`, так и без профилировки).

## 2026-12-06, 17:27 МСК · [VANTA]
- **Файлы**: `BetterPlugin.cs`, `History/FaceitMatchDetails.cs`, `History/FaceitScouting.cs`, `History/HistoricalTop20.cs`, `History/HistoricalDisplay.cs`, `History/InventoryShop.cs`, `GrandSlam/GrandSlamPanel.cs`
- **Что сделано**:
  - `FaceitMatchDetails.cs`: перед отрисовкой ростера матча вызываются `PrepareBadgeIcons()` и `PrepareLadderArt()`, а в `DrawMatchTeam` добавлена проверка `LadderArtAlive(levelSprite)` с фолбеком на встроенную иконку/номер уровня (или прозрачный спрайт) — убран белый квадрат справа от ника в окне деталей матча FACEIT.
  - `FaceitScouting.cs`: `Open()` переиспользует уже собранный ладдер `liveLadder.Players` / `liveLadder.Elo` при `liveLadder.Day >= day - 1` вместо синхронного перебора всех `DataPlayer` и турниров, `Render()` собирает фильтры за один проход, `UpdateRows()` кеширует `RootImage` и очищает уничтоженные записи `pendingImages`.
  - `HistoricalTop20.cs` и `HistoricalDisplay.cs`: пред-индексация `byNick` в `HistoricalTop20`, кеширование `PlayerStatsData.EndOf`, O(1) дедупликация в `Filled` по `HashSet`, отмена лишней пересортировки и лишних вызовов `TrophiesTab.Show()` когда исторические записи не добавлены, а в `FilledCups` кеш-проверка `renderedCups/renderedStamp` перенесена выше LINQ-подсчёта `knownMvpCount`.
  - `InventoryShop.cs`: `RenderMarket` выносит `marketQuery.Trim()` из цикла, убирает замыкания `Array.Find` и предварительно задаёт ёмкость `offers`.
  - `GrandSlamPanel.cs` и `BetterPlugin.cs`: `NavigationDiagnostics.Tick()` вызывается только при `Plugin.Verbose.Value`, проверка `_items` на `"emgrandslam"` без LINQ, а в `BetterPlugin.Tick` фоновые `PlayerPortrait.Tick()`, `VrsDatabaseRefresh.Tick()`, `InventoryShop.Tick()` и `Poll()` пропускаются во время `BatchDayPace.Running || CalendarController.IsDayBeingComputed`.
- **Сборка и артефакты**: `dotnet build -c Release -p:TesterBuild=false` — `0` ошибок (`75` предупреждений); `IamgriBetter.dll` (`50 339 840` байт, SHA256 `8C554E74035C9E72DE434F10AFBED2D76EE445B006F75D911239BAF5131112A9`) задеплоен в игру и перепакован в `bONE Better 2.0-fixed.zip` (`76` записей, `168 690 753` байт).
- **Проверки**: Требуется запуск в игре (`FACEIT -> детали матча`, быстрое переключение вкладок профиля/предметов/турниров, скип дней в долгой карьере).

## 2026-12-06, 16:23 МСК · [VANTA]
- **Файлы**: `BetterPlugin.cs`, `History/FaceitLadderEngine.cs`, `History/FaceitArchives.cs`, `History/FaceitLadderRuntime.cs`, `History/FaceitScouting.cs`, `History/TalentReports.cs`, `History/MonthlyProspects.cs`, `History/AnnualProspects.cs`, `History/ProfileEnhancements.cs`, `History/BatchDayPace.cs`, `History/StickerSaveRecovery.cs`, `ThirdPlace/ThirdPlaceManager.cs`, `ThirdPlace/EnginePatch.cs`
- **Что сделано**:
  - Убран главный раздуватель сейвов/RAM в долгих карьерах (`faceit-v2-*.json.gz` хранил ~69k матчей / 30 дней / 13.4 МБ и перезаписывался каждый день + копировался синхронно в `iamgri-career.zip` на каждом автосейве за 5.3 с): окно оперативного хранения в `state.Games` сокращено до 2 последних дней (`state.Day - 1`), остальные дни сохраняются в `.history/<day>.json.gz`, а в `AdvanceLadder` убраны аллокации LINQ (`Take`/`Skip`/`Select`/`Where`).
  - `PeriodHistory` при просмотре полного профиля (`allTime` с готовым `view.Career`) читает архивы с конца до первых 30 матчей вместо декомпрессии всех 258 файлов карьеры (~92 МБ); `SharedFaceitHistory` подхватывает `.history` при нехватке в памяти.
  - `FaceitLadderRuntime.TickLadder` отложен при скипе дней (`BatchDayPace.Running` / 2.5 с простоя, если окно FACEIT закрыто).
  - `BetterPlugin.Tick` и `ProfileEnhancements.Tick` пропускают фоновые тики во время `BatchDayPace.Running`, а `ProfileEnhancements` и `TalentReports` (`checkedDay`) больше не маршалят `DataPlayers.List`/`PlayerStatsDatabase` каждые 0.5 с после завершения импорта/месячных отчётов; `MonthlyProspects` фильтрует турниры по диапазону дат перед чтением матчей.
  - `BatchDayPace` убирает короткие фиксированные паузы `WaitForSeconds` (`<= 2.5 с`) в `_NextDayLoop_d__54` и (`>= 0.04 с .. <= 2.5 с`) в `_NextDay_d__53`.
  - `StickerSaveRecovery.PrepareExisting` и `ThirdPlaceManager.SyncTodayMatches` переведены на инкрементальную/кешированную проверку (`emails` и `(slot, day, count)`).
- **Сборка и артефакты**: `dotnet build -c Release -p:TesterBuild=false` — `0` ошибок (`75` предупреждений); `IamgriBetter.dll` (`50 339 328` байт, SHA256 `6775D891EF7F88E3A66B35268CFB9960CDCD8936ED08F67FB50149EE8C05091B`) задеплоен в игру и перепакован в `bONE Better 2.0-fixed.zip` (`76` записей, `168 656 729` байт).
- **Проверки**: Требуется замер скорости скипа дней и автосейва в 8-месячной карьере `91673`.

## 2026-12-06, 16:00 МСК · [VANTA]
- **Файлы**: `History/BracketListRecovery.cs`
- **Что сделано**: Добавлен префикс `SafeFit` на `TournamentBracketPage.Fit` (активен только когда `all.Count > cap`, например 32 команды на `PGL Singapore Major 2026`), заменяющий `Enumerable.Take/Skip().ToList()` над приватным `StandingsView.Entry` на прямое индексирование `IList` и кешированное связывание полей `StandingsView.Entry` / `Tr.F` с актуальной сборкой после перезагрузки `EMSkinCore` — устраняет `EntryPointNotFoundException` в `IEnumerable<StandingsView.Entry>.GetEnumerator()`, обрывавший `Refresh` до отрисовки `Сетка` и `Итоговые места`.
- **Сборка и артефакты**: `dotnet build -c Release -p:TesterBuild=false` — `0` ошибок (`75` предупреждений); `IamgriBetter.dll` (`50 339 328` байт, SHA256 `5D62765CE040895175524F1A38F6993FF60B46E0D82EF529B1A3FEF5834F7DB3`) задеплоен в игру и перепакован в полный тестерский архив `bONE Better 2.0-fixed.zip` (`76` записей, `168 656 498` байт).
- **Проверки**: Требуется открыть `PGL Singapore Major 2026 -> Плей-офф` в игре и убедиться, что отображаются сетка и «Итоговые места».

## 2026-12-06, 15:50 МСК · [VANTA]
- **Файлы**: `History/FaceitScouting.cs`, `History/GameReleaseLeave.cs`
- **Что сделано**:
  - `FaceitScouting.cs`: добавлен постфикс на `Sidebar.Tick` (`SyncSidebarLayout`), отслеживающий реальное изменение высоты `EMSidebar` после первого пересчёта `CanvasScaler` (`1200 -> 1080` на `1920x1080` и при смене разрешения) и пересчитывающий раскладку верхних групп, `GFaceit`, `FACEIT` и `Предметы` от базовых координат без наложения на `Настройки`.
  - `GameReleaseLeave.cs`: убран безусловный сброс блокировки дня для неотвеченного `better-gta6-request`; добавлены хуки `DataTalks.CanBeAnswered(DataTalk/DataUser)` и `TalkContent.Renew` (`RestoreButtons` восстанавливает кнопки `Да`, `Нет` и `Не отвечать`), а `SyncUnansweredDialog` возвращает `true` (перекидывает в чат и не пускает день дальше), пока игрок не выберет `Да`, `Нет` или `Не отвечать`, и сразу снимает блокировку после любого из трёх действий.
- **Сборка и артефакты**: `dotnet build -c Release -p:TesterBuild=false` — `0` ошибок (`75` предупреждений); `IamgriBetter.dll` (`50 338 304` байт, SHA256 `DB45A63F56DFB5D1503D9616D467BD8D58EE75B9CBD6F11D2D9878CB9287B30A`) задеплоен в игру и перепакован в полный тестерский архив `bONE Better 2.0-fixed.zip`.
- **Проверки**: Требуется запуск игры на `1920x1080` (сайбдар под `ДРУГОЕ` над `Настройки`) и проверка перенаправления/ответа/игнора в диалоге GTA VI `2026-11-19`.

## 2026-12-06, 13:56 МСК · [VANTA]
- **Файлы**: `History/GameReleaseLeave.cs`
- **Что сделано**: Убран Harmony-хук на виртуальный метод `TalkEventEngine.BeforeNextDay`, из-за которого нативный IL2CPP trampoline падал с `NullReferenceException` в каждом кадре. Сохранены безопасные хуки `NextDay`, `AnswersOffered`, `ClickAnswer`, `ClickIgnore`, `IgnoreTalk`, `IsHaveUnAnswerDialog` (сброс блокировки пропуска дня при активном `better-gta6-request`) и `CheckDialogResult`.
- **Сборка и артефакты**: `dotnet build -c Release -p:TesterBuild=false` — `0` ошибок (`75` предупреждений); `IamgriBetter.dll` (`50 335 232` байт, SHA256 `096C3EB15B0C60B8C3C9FEA9601DDFC0D581C5D776D439D6C4F33995E041BAE2`) задеплоен в игру и перепакован в полный тестерский архив `bONE Better 2.0-fixed.zip` (`76` записей, `168 654 802` байт).
- **Проверки**: Требуется запуск игры для проверки отсутствия краша при запуске/переходе дня, проверки поведения 1920x1080 сайдбара и игнора GTA VI диалога.

## 2026-12-06, 13:24 МСК · [VANTA]

- Доработка 1080p сайдбара и полного разблокирования игнора GTA VI (`History/FaceitScouting.cs`, `History/GameReleaseLeave.cs`):
  - **Сайдбар (`FaceitScouting.cs`):** в `Sidebar.Build()` до первого кадра layout значения `rect.height` ещё `0` и `pivot.y == 1`, из-за чего прежняя формула `-rect.anchoredPosition.y + rect.rect.height * (1 - rect.pivot.y)` занижала нижнюю границу на `40px` и не учитывала высоту `settings` (`sizeDelta.y = 40`). Исправлен расчёт через `sizeDelta.y`, `pivot.y` и высоту родительского `Canvas`/`RectTransform`, добавлена строка диагностики `[Better/FACEIT] Sidebar fit`.
  - **Игнор и пропуск дня GTA VI (`GameReleaseLeave.cs`):** добавлены перехваты `TalkContent.ClickIgnore`, `DataTalks.IsHaveUnAnswerDialog` (снимает блокировку пропуска дня, если открыт только вопрос `better-gta6-request`, не затрагивая нативные диалоги) и `TalkEventEngine.BeforeNextDay`, а `IsQuestion` распознаёт также уже повреждённые старым «Не отвечать» диалоги, закрывая их (`talk.IsEnd = true`) и возвращая возможность ответить или пропустить день.
- Сборка `Release` (`TesterBuild=false`): **0 ошибок** (75 предупреждений). `IamgriBetter.dll` установлена в игру (SHA256 `1511EB26D7B16308BEFDCA0C9F2F9876E8019461FB860AB07ECA0F3F5B1EB171`), архив `IamgriBetter-2.0-Bugfixes.zip` обновлён.

## 2026-12-06, 13:15 МСК · [VANTA]

- Исправлены сценарии GTA VI и защита ников/ролей тестеров (`History/GameReleaseLeave.cs`, `History/TesterPlayers.cs`, `History/ProfileEnhancements.cs`):
  - **Ивент GTA VI (`GameReleaseLeave.cs`):** убран принудительный блок перехода на следующий день (`IsHaveUnAnswerDialog` -> заменено обработкой `DataTalks.IgnoreTalk` + автозакрытием устаревших незавершённых вопросов после 19 ноября); удалён вызов `PhysicalStatus.SetVacation(2)` (который 19 ноября оставлял состав <5 активных игроков и срывал инвайт/регистрацию на мейджор), вместо него при одобрении остаётся активный статус состава и через 2 дня выдаётся бонус формы без снятия с турниров и без штрафа к морали при отказе.
  - **Ники и роли тестеров (`TesterPlayers.cs`, `ProfileEnhancements.cs`):** добавлен `TesterPlayers.Attach`, запрещающий `Regens.UniqueNick`, `Regens.RepairNicks` и сторонним записям в `DataUser.Nick` переименовывать игроков `bone-tester-*` (ранее `molonty` и `adikq` переименовывались из-за совпадения с `db_players.csv`, а при смене слота/сохранении могли переименоваться повторно); `Repair` восстанавливает эталонный ник тестера и корректную роль (`AWPer`, `IGL`, `Entry`, `Lurker`, `Rifler`) для свободных агентов и игроков с восстановленными статами.
- Сборка `Release` (`TesterBuild=false`): **0 ошибок** (75 предупреждений). `IamgriBetter.dll` установлена в игру (SHA256 `09BB1E33C84D0E8F3534BAC4F5969D5FA9C417D6236B51C4DCEB241501BED19D`), архив `IamgriBetter-2.0-Bugfixes.zip` обновлён.

## 2026-12-06, 13:06 МСК · [VANTA]

- Исправлены 6 багов сборки 2.0 (источник `src_2_0`):
  - **Сайдбар на 1920×1080 (`History/FaceitScouting.cs`):** динамическое вычисление высоты панели и верхней границы «Настройки»; при нехватке места автоматически сжимаются отступы групп (а при более низком разрешении — и шаг кнопок), чтобы «ДРУГОЕ», «FACEIT» и «Предметы» гарантированно не налезали на «Настройки».
  - **Раунд из 8 команд в квалификациях/BLAST (`History/QualifierSchedule.cs`):** убрано ограничение `stage.Round != 0 || MatchIdList.Count > 0`; `TryPrepare` и `CanFinish` проверяют открытые матчи и готовность пары в текущем раунде (`StageBucket(stage.Round, 0)`), чтобы 2-й и 3-й раунды плей-офф/квалификаций (`q-ko*` и нокаут-стадии) создавали матчи и не завершались до их розыгрыша.
  - **Синхронизация уровня FACEIT и перспектов (`History/FaceitScouting.cs`, `History/FaceitLadderEngine.cs`, `History/FaceitMatchDetails.cs`):** добавлен единый расчёт `LevelFor(elo)`; уровень теперь пересчитывается в `PlayerGame`, `AdvanceLadder` (включая `RosterChanges` новых игроков) и при отрисовке бейджей в комнате матча (`FaceitMatchDetails`), устраняя расхождение между профилем (например, 7 lvl / 1444 Elo) и комнатой матча (9 lvl).
  - **Трофеи клубов и краш сетки мейджора (`ThirdPlace/StandingsPatch.cs`, `History/HistoricalDisplay.cs`, `History/ClubStripRecovery.cs`):** ленивое пересвязывание типов `StandingsView+Entry` по фактическому `entries[k].GetType()` и защитный `try/catch` в `StandingsPatch`, чтобы при перезагрузке `EMSkinCore` вкладка «Сетка» не падала с `ArgumentException` на квадратике «Сетка»; нормализация null-имён турниров (`TournamentName ?? "?"`) и санитизация `_honours`/`_strip*` в `ClubStripRecovery.SanitizeBeforeFill`, чтобы `FillStrip` не прерывался `NullReferenceException` после `_trophies.Clear()`.
  - **Смена джерси и рандомные характеристики тестеров (`History/TesterPlayers.cs`, `History/StickerPortrait.cs`, `History/PortraitEditor.cs`, `History/PlayerPortrait.cs`):** для игроков с префиксом `bone-tester-` (`IsTester`) подключён разбор головы через `PhotoSwap.FaceOf`, доступ к редактору джерси и подбору форм из пула клубов `PhotoSwap._clubs` даже в статусе свободного агента (не затрагивая прочих ИИ-агентов), выставлена пометка `Тестер iamgri мода` в `Biography`; добавлена генерация и авто-ремонт 20 ролевых рандомных атрибутов (`1..20`) при создании/загрузке.
- Сборка `dotnet build src_2_0/src/IamgriBetter.csproj -c Release -p:TesterBuild=false -o src_2_0/out` прошла с **0 ошибок** (75 предупреждений). `IamgriBetter.dll` установлена в игру (SHA256 `FE84AA943D2C4D62B69E12C28AEF8274C3DDE6F0C962C9EBF5AC8EA410BEB9B8`) и упакована в `IamgriBetter-2.0-Bugfixes.zip`. В игре нужно визуально проверить: 1080p сайдбар, доигрывание раунда из 8 команд в `q-ko16-4`/BLAST, сетку мейджора после перезагрузки сейва, полосу трофеев клубов, бейдж уровня в комнате матча FACEIT и портреты/статы тестеров.

## 2026-11-30, 13:21 МСК · [VANTA]

- Перевод раздела FACEIT на единую палитру **EMSkin** + шрифты **Geist** (`History/FaceitScouting.cs`, `History/FaceitLeaderboardUi.cs`, `History/FaceitDetails.cs`, `Resources/faceit-fonts/Geist-Bold.ttf`, `Resources/faceit-fonts/Geist-Regular.ttf`):
  - **Шрифты:** встроены присланные `Geist-Bold.ttf` (128 868 Б) и `Geist-Regular.ttf` (126 048 Б) с кэшем `bone-faceit-fonts-v2`; `Draw(...)` переведён на `StyleLadderText` — `Geist` теперь применяется во всём разделе (и лидерборд, и профиль игрока, и графики/тултипы).
  - **Палитра EMSkin вместо чёрного `#060606` / `#0E0E10`:** `Ladder` (`Page`, `Panel`, `Card`, `Well`, `HeadBg`, `RowAlt`, `Line`, `ControlLine`, `Heading`, `Secondary`, `Placeholder`, `Hover`) и `Green`/`Red` читают цвета активной темы EMSkin через `ui.Colour(...)`; убраны глухие тёмно-коричневые блоки баннера (`DiagonalBannerTexture` заменён на лёгкий полупрозрачный оранжевый градиент поверх `Ladder.Well`), добавлена зебра-подсветка строк (`RowAlt`), заголовки (`HeadBg`), hover-подсветка кнопок профиля и 3-уровневая иерархия карточек `Page -> Card -> Well/HeadBg` как в разделе статистики EMSkin.
- Сборка `dotnet build -c Release` прошла с 0 ошибок (83 предупреждения), DLL скопирована в игру и упакована в `IamgriBetter-FACEIT-UI.zip`.

## 2026-11-30, 13:07 МСК · [VANTA]

- Визуальный и функциональный редизайн раздела FACEIT под стиль оригинала 1:1 и EMSkin (`History/FaceitScouting.cs`, `History/FaceitLeaderboardUi.cs`, `History/FaceitDetails.cs`, `History/FaceitCareerData.cs`, `BetterPlugin.cs`):
  - **Лидерборд:** убраны серые высокие прямоугольники вокруг аватаров топ-3 (единые круглые аватары); исправлен нечитаемый чёрный текст на красных плашках `#4..#1000` (теперь белый с увеличенными отступами); кнопка «Сброс» получила рамку; в режиме «Поиск талантов» выводится реальный статус потенциала/скаутинга из `Growth` / `ScoutKnow`.
  - **Профиль игрока (без 80% пустого чёрного экрана):** убран дубликат фото в правом баннере; слева оформлена компактная колонка с круглым аватаром, действиями (профиль в игре, шортлист, скаут) и карточкой скаутинга/рыночной цены (`MarketPrice.Of`, `ScoutKnow.HiddenKnowledge`); справа добавлены вкладки «ИТОГИ» и «ТАЛАНТ И НАВЫКИ», баннер сезона с диагональным узором и реальным мировым рангом, сетка 2×4 показателей карьеры и сезонная кривая ELO (когда сыгранных карт в сейве ещё 0), а также разбор атрибутов/потенциала при изучении скаутом.
  - **Отзывчивость:** `FaceitScouting.TickFrame()` подключён к кадровому циклу в `BetterPlugin.Tick()`, чтобы поиск (150 мс) и подгрузка портретов срабатывали без полусекундной задержки.
- Сборка `dotnet build -c Release` и установка в игру выполнены после правок.

## 2026-11-30 · [GPT]

- `History/FaceitScouting.cs`, `History/FaceitCareerData.cs`, `History/FaceitCountryNames.cs` — поиск с задержкой 150 мс, лидерборд, таланты и свободные агенты, фильтры и сортировка. Панель и строки переиспользуются, загрузка изображений ограничена видимым экраном. Подключены Growth, RoleStars, RolePrefs, ScoutKnow, Watchlist и реальные записи истории матчей. Elo отображается как внутриигровая оценка.
- Release — 0 ошибок, 83 предупреждения. В тихой копии проверены перелистывание, поиск, переключение режимов, сброс, профиль и шортлист. DLL установлена, SHA256 8A4F154CE20CB98F33FA25F2B7B1D78BB4DE69DFC1B051923634E8449CFEBFEF. Внешний вид на основном разрешении, время загрузки холодных портретов и назначение скаута в игре ещё нужно проверить.

## 2026-11-28, 14:56 МСК · [GPT]

- `History/AiTransferSchedule.cs` — лимит обычных клубов в трансферном поиске снижен с 24 до 12 в день. Приоритетные клубы, клуб пользователя и его академия по-прежнему проверяют рынок ежедневно.
- На копии сейва от 1 декабря медиана первых пяти переходов составила 1 586 мс при лимите 24 и 1 130 мс при лимите 12. Полные замеры в `../day-benchmark/dec-24-clubs-unity.log` и `dec-12-clubs-unity.log`.
- Release — 0 ошибок, 83 предупреждения. `perfcheck` прошёл. DLL установлена, действующий `NonPriorityTransferClubsPerDay` изменён с 24 на 12. Прежние DLL и конфиг в `../fast-days-12-backup`. Архив `outputs/subscribers/IamgriBetter-2.0.0-dev-faster-days.zip` совпадает с установленной DLL. SHA256 F197EDBB75C9B2E192DD8DEA29EA013704BF6072F2ACCF86A6393B54BE823ACD.

## 2026-11-28, 14:45 МСК · [GPT]

- Журнал Unity на основной установке показал 12 471 мс на день, из них 11 618 мс в `ContractEngine.NextDay`. На изолированной копии того же сохранения `AITransfers` занял 15 117 мс за два дня.
- `History/AiTransferSchedule.cs`, `History/ProfileEnhancements.cs`, `BetterPlugin.cs` — трансферный поиск и оптимизация состава обходят по очереди до 24 обычных клубов ИИ за день. Приоритетная группа игры, клуб пользователя и его академия сохраняют ежедневный поиск. Лимит применяется в одиночной карьере. Значение `Performance.NonPriorityTransferClubsPerDay=0` возвращает полный поиск.
- В прогоне до 27 ноября на копии сохранения два перехода сократились с 8 289 и 8 533 мс до 2 633 и 1 862 мс. Сам `AITransfers` за два дня сократился с 15 117 до 2 108 мс. Журналы `../day-benchmark/baseline-unity.log`, `faster-unity.log`, `baseline-bepinex.log`, `faster-bepinex.log`.
- Release — 0 ошибок, 83 предупреждения. Тестовую диагностику убрали, DLL установлена и сверена с архивом `outputs/subscribers/IamgriBetter-2.0.0-dev-fast-days.zip`. Предыдущая DLL в `../day-perf-build/before-transfer-rotation.dll`. SHA256 D1F2F996CD9908E3F3E71E424A1ADEFB6463FA6348362770149CE821BD056813.
- Установленная версия повторно проверена на копии сохранения без диагностических хуков. Пять последовательных переходов до 30 ноября заняли 1 979, 1 973, 2 092, 2 104 и 2 097 мс. Журналы `../day-benchmark/release-unity.log` и `release-bepinex.log`.

## 2026-11-28, 14:18 МСК · [GPT]

- `History/TransferCalculationCache.cs`, `History/ProfileEnhancements.cs` — в отдельных трансферных проходах ИИ переиспользуются оценки стоимости, зарплаты и снайперов, а также состав клуба для проверки снайпера. Кэш очищается по завершении прохода и сбрасывается при изменениях контрактов, офферов и ролей. Неактивные клубы EMSkin исключаются из двух списков трансферного поиска заранее. При загруженном PerfBoost эти патчи встроенного мода пропускаются.
- `ThirdPlace/ThirdPlaceManager.cs`, `ThirdPlace/EnginePatch.cs` — групповые матчи и четвертьфиналы больше не запускают поиск матча за третье место в хранилище. Полуфиналы и финалы продолжают обрабатываться.
- Release — 0 ошибок, 83 предупреждения. `perfcheck` подтвердил сигнатуры игры, замену вызова чтения состава в EMSkin и типы матчей, которые требуют проверки. DLL установлена с резервной копией в `../day-perf-build/before-transfers-and-matches.dll`. Архив `outputs/subscribers/IamgriBetter-2.0.0-dev-simulation.zip`. SHA256 сборки, установленной DLL и архива совпадает — 75D283FE125D8AFF2A6E5E81BF50747AD7B31E98D422B6F1811967B344726E1F. Длительность перехода дня после установки пока не подтверждена в игре.

## 2026-11-28, 13:58 МСК · [GPT]

- `History/MarketPerformance.cs` — в синхронных проходах MarketView.EnsureMap/Ladder.Pool служебные historical/role-награды отфильтрованы из копии списка TourData.IdsNewestFirst. Они не содержат матчевой статистики. История в базе сохраняется.
- В тех же проходах TourData.Resolve повторно использует DataTournament по ID, включая отсутствие записи, вместо повторного ChunkedStorage.Get для каждого игрока. Кэш локален потоку, очищается finalizer по окончании прохода и при исключении. Вне прохода используется исходное чтение.
- `History/ProfileEnhancements.cs`, `GrandSlam/Plugin.cs` — импорт истории и обслуживание архива откладываются до завершения IsDayBeingComputed/IsDayInProgress. Обработка очереди сохранений Grand Slam выполняется до этой проверки.
- Проверка на реальной EMSkinCore.dll подтвердила замену ровно одного вызова хранилища в Resolve. Проверены фильтрация только внутри прохода и порядок игровых турниров. Остальные perfcheck проходят. Release 0 ошибок, 83 предупреждения.
- DLL установлена, копия предыдущей в `../day-perf-build/before-storage-fix.dll`. Архив `outputs/subscribers/IamgriBetter-2.0.0-dev-day-performance.zip` сверен со сборкой и установленной DLL. SHA256 7FA1C7F0DD92A2BC8CB91120019AB04E7D8456BD77F14C012CB409D2515C7D06.
- Полный переход дня в запущенной игре не проверен. Эти исправления убирают подтверждённые кодом повторные обращения, но фактическое время симуляции после установки пока неизвестно.

## 2026-11-28 · [GPT] · дополнительная проверка скорости дней

- Свежий LogOutput показывает MarketView 54–108 мс и Ladder 257 мс. Полная причина долгого перехода дня пока не установлена.
- `History/MarketPerformance.cs` — повторные RoleStars.Of переиспользуются только внутри синхронного чтения пула MarketView/ Ladder. Кэш отдельный для потока, очищается finalizer при выходе, включая исключение. Между проходами данные вычисляются заново.
- Release в `../day-perf-build` — 0 ошибок, 83 предупреждения. DLL установлена, предыдущая сохранена в `../day-perf-build/previous.dll`. Архив performance предыдущего блока эту дополнительную правку не содержит.
- Ускорение реального перехода дня после этой правки ещё не проверено. Требуется дальнейшая диагностика полного цикла.

## 2026-11-28, 13:40 МСК · [GPT]

- Оптимизация по справочнику EM2026PerfBoost. `BetterPlugin.cs`, `GrandSlam/Plugin.cs`, `GrandSlam/AwardPipeline.cs`, `GrandSlam/EmSkinUi.cs`, `UpdateFeatures/Plugin.cs` — общий кадровый хук, кэшированные делегаты, обслуживание интерфейса по таймеру, потоковый хеш сохранений.
- `GrandSlam/ResultRecovery.cs`, `GrandSlam/GrandSlamMail.cs` — порционная обработка архива турниров и новых писем вместо повторного полного обхода. Живые результаты обрабатываются штатным событием.
- `History/DayPerformance.cs`, `History/HiddenPages.cs`, `History/ProfileEnhancements.cs` — ускоренный сбор ежедневного пула ИИ, пропуск частых обновлений скрытых страниц. FastAiPlayerPool включён по умолчанию, SoloAiPoolDays=1. Продление кэша до 2–3 дней доступно явно для одиночной игры. При установленном PerfBoost собственный патч пула пропускается.
- `History/BadgeColours.cs`, `History/MenuPresentation.cs`, `History/TournamentTabs.cs`, `History/CareerClicks.cs`, `History/PlayerStickers.cs`, `History/PlayerPortrait.cs`, `History/MajorArtwork.cs`, `History/CoreBuyoutRecovery.cs`, `UpdateFeatures/Bridge.cs` — сокращены reflection, обходы элементов и временные массивы, галерея обновляет видимый диапазон при прокрутке. Для кнопок галереи добавлена привязка Unity click.
- `Multiplayer/Engine/CareerFiles.cs`, `Multiplayer/Engine/ContinueButton.cs`, `ThirdPlace/EnginePatch.cs` — кэш инициализатора меню, ограничение частоты обновления кнопки, выход при пустой очереди.
- Release — 0 ошибок, 83 предупреждения. Проверки mpcheck и prizecheck прошли. perfcheck проверяет фабрику кандидатов на реальной EMSkinCore.dll (8 полей) и 7 границ срока кэша. Это изолированные проверки, фактические FPS, симуляция карьеры и Steam-лобби ещё не проверены.
- DLL установлена с резервной копией в `../performance-backup-20261128-1340`. Архив `outputs/subscribers/IamgriBetter-2.0.0-dev-performance.zip`. SHA256 установленной DLL и DLL архива совпадает со сборкой — D48E52439A47C63A2B30103403D2E37AF94CA219C5E80E15151C2B063DDF614A.
- Осталось проверить в игре выдачу наклеек, клики и ускорение дней на длинной карьере. Новое письмо заявки на мейджор с выбором stand-in отложено согласно приоритету оптимизации.

## 2026-11-28, 08:39 МСК · [GPT]

- `History/CareerClicks.cs`, `History/TournamentTabs.cs`, `History/ProfileEnhancements.cs`, `BetterPlugin.cs` — вкладки EMSkin и ответы на приглашения используют событие кнопки Unity с отложенной обработкой. Верхние элементы почты и приглашения перемещены над содержимым.
- `History/RealisticCareer.cs` — снят патч `Calendar.Plan` после ошибки `EntryPointNotFoundException` на двух новых карьерах из присланного лога. Корректировки плана 2026 из этого патча уступают значениям EMSkin.
- `ThirdPlace/EnginePatch.cs`, `ThirdPlace/Plugin.cs`, `ThirdPlace/ThirdPlaceManager.cs` — встроенный мод не дописывает матчи в список во время обработки ИИ.
- Release собран с 0 ошибок и 83 предупреждениями, DLL установлена и сверена с архивом. Новая карьера, клики и продвижение дня в игре ещё не проверены.

## 2026-11-27, 18:25 МСК · [GPT]

- `History/PlayerPortrait.cs`, `History/StickerPortrait.cs`, `BetterPlugin.cs` — подсказка кнопки ↻ использует стиль надписи у трофеев команды. Сохранённый вариант подхватывается общим загрузчиком портретов EMSkin. При готовности варианта сбрасывается кэш выбранного игрока и обновляются его созданные портреты.
- Release собран с 0 ошибок и 83 предупреждениями. Подстановка через Harmony проверена на .NET 6. DLL в игре и архиве совпадают со сборкой, файл с четырьмя сохранёнными вариантами не изменился. Перезапуск игры и проверка экранов остаются.

## 2026-11-27, 18:02 МСК · [GPT]

- `History/SingaporeInvites.cs` — дата рассылки зимнего мейджора с 2027 года перенесена на 1 ноября. Уже отправленные приглашения сохраняются. Сценарий Singapore 2026 и летние мейджоры сохраняют свои даты.
- `History/MajorStickerEligibility.cs`, `History/ProfileEnhancements.cs` — перед формированием выплаты проверяются пять сыгранных серий за клуб до старта мейджора в шестимесячном окне. Освободившееся место может занять бывший участник состава с нужным числом серий. При недостаточной истории используется состав игры.
- `History/PlayerPortrait.cs`, `History/StickerPortrait.cs` — кнопка на портрете перебирает доступные джерси текущего клуба через очередь EMSkin и сохраняет локальный выбор.
- Release собран с 0 ошибок и 83 предупреждениями. Семь проверок даты инвайтов прошли. DLL в игре и архиве совпадают со сборкой. Рассылку, выдачу наклеек и переходы между джерси ещё предстоит проверить в карьере.

## 2026-11-27, 17:34 МСК · [GPT]

- `History/StickerDetails.cs` — у ника шрифт Inter Bold и межбуквенный интервал из строки победителя в письме Grand Slam.
- Release собран с 0 ошибок и 83 предупреждениями. DLL в игре и архиве совпадают со сборкой. Визуальная проверка остаётся.

## 2026-11-27, 17:28 МСК · [GPT]

- `History/StickerDetails.cs` — ник набран полужирным основным шрифтом EMSkin. Ник, эмблема и подпись клуба центрируются в области слева от портрета.
- Release собран с 0 ошибок и 83 предупреждениями. Проверены границы шапки при 48 размерах. DLL в игре и архиве совпадают со сборкой. Внешний вид в Unity ещё не проверен.

## 2026-11-27, 17:22 МСК · [GPT]

- `History/StickerDetails.cs` — увеличены ник игрока и эмблема клуба в шапке карточки наклейки. Размер длинного ника подгоняется по доступной ширине.
- Release собран с 0 ошибок и 83 предупреждениями. Проверены границы шапки на 20 размерах. DLL в игре и архиве совпадают со сборкой. Визуальная проверка в Unity остаётся.

## 2026-11-27, 17:11 МСК · [GPT]

- `History/PlayerStickers.cs`, `History/StickerDetails.cs` — справа полноразмерная карточка с портретом, клубным оформлением и интерактивной наклейкой. Если формы клуба выпуска нет, показывается портрет из профиля. Логотипы и названия организатора и победителя открывают завершённый турнир карьеры. Для исторических турниров выводятся архивные сведения.
- `History/TournamentEarnings.cs`, `History/ProfileEnhancements.cs` — карьерные призовые распределяются по турнирному составу на местах с выплатой. Если таблица предусматривает долю игроков, используется она. Для полностью клубных призов в статистику включается 10% без операции с клубным балансом. Расчёт учитывает уже записанные начисления, архивные турниры повторно не рассчитываются.
- Release собран с 0 ошибок и 83 предупреждениями. Тест расчёта прошёл для третьего и седьмого мест, запаса без сыгранных раундов, уже начисленной суммы и повторной обработки. DLL в архиве и папке игры сверена со сборкой. Остаётся проверить в Unity отрисовку, переход по логотипам и реальные начисления после турнира.

## 2026-11-27, 12:28 МСК · [GPT]

- `History/PlayerStickers.cs`, `History/StickerDetails.cs` — клик по наклейке открывает панель с данными выпуска и интерактивным предпросмотром. Квадратная кнопка открывает прежний полноэкранный 3D-просмотр.
- `History/StickerPortrait.cs` — форма подбирается по клубу выпуска. Используются готовый снимок в нужной форме или очередь сборки портретов EMSkin. Проверено наличие исходников s1mple для BC.Game и формы NAVI в локальном фотопаке.
- `History/MenuPresentation.cs`, `Multiplayer/Engine/Iamgri.cs`, `Multiplayer/Engine/PageKit.cs` — у надписи «Мультиплеер» фиксированный размер, привязка к исключениям EMSkin обновляется при смене ядра. Плашка NEW вынесена за пределы подписи.
- Release собран с 0 ошибок и 83 предупреждениями из существующих файлов. DLL в архиве и в папке игры совпадает со сборкой. Осталась проверка в Unity внешнего вида карточки, реакции на курсор и текста меню.

## 2026-11-27, 11:56 МСК · [GPT]

- `History/PlayerStickers.cs` — выпуски в профиле теперь прокручиваются по вертикали от новых к старым. Карточки новых видимых рядов создаются по мере прокрутки, максимум один ряд за кадр. Клик открывает 3D-просмотр выбранного выпуска и варианта.
- `History/MenuPresentation.cs` — в главном меню выводятся `IAMGRI BETTER 2.0.0` и подпись `dev-build and iamgri better` с номером установленного EMSkin. Версия метаданных плагина не менялась. В `Multiplayer/Engine/Iamgri.cs` убрана правая кнопка «Играть», пункт открывается нажатием на строку.
- Release собран с 0 ошибок. Архив и установленная DLL сверены. Осталось проверить прокрутку, выбор 3D-карточки и подписи в самой игре.

## 2026-11-27, 11:45 МСК · [GPT]

- `History/PlayerStickers.cs`, `PlayerAutographs.cs`, `HistoricalAutographs.cs`, `HistoryRules.cs` — исторические выпуски отображаются в тех же четырёх игровых вариантах и открываются в том же 3D-просмотре, что и карьерные. Старые клубы сопоставляются с ID клуба в сохранении для эмблемы. Метаданные мейджора берутся из исторической базы, исторические карточки не содержат выдуманных продаж и выплат.
- `Resources/historical_autographs.tsv` — убраны внешние ссылки и повторы вариантов одного выпуска. Сохранены 2065 сочетаний турнира, игрока и клуба.
- Release собран с 0 ошибок. Проверены источники данных Cologne 2015, отсечки Budapest 2025 и Cologne 2026 и вызовы игрового `StickerView.ShowAutograph` у карточки и просмотрщика. Архив и установленная DLL сверены. Осталось визуально проверить карточки и 3D на старом и новом сейве.

## 2026-11-27, 09:18 МСК · [GPT]

- `Multiplayer/Engine/DayProgress.cs`, `MpGame.cs`, `Multiplayer/Net/NetSession.cs`, `ILockstepGame.cs` — добавлено затемнение с целевой датой для сетевого пропуска. Хост, участник и локальный режим по очереди показывают экран за кадр до расчёта. Автопропуск выполняет один день за вызов транспорта. Клиент обрабатывает следующие сообщения после завершения уже принятого дня.
- `Multiplayer/Engine/ListAudit.cs`, `MpGame.cs` — полный диагностический обход игроков, персонала, команд и турниров теперь идёт только при `-mp-list-audit` или `-mp-loan-trace`. Обновление экранов после пачки сетевых команд объединено. Контрольные суммы и частота сохранений сохранены.
- В исходном логе сетевой сессии сохранение занимало 1,24–1,38 с в день, симуляция 0,56–1,50 с. Новый профиль скорости в игре ещё не снят.
- `../mpcheck/DayQueueCheck.cs`, `Program.cs`, `mpcheck.csproj` — проверены два тестовых клиента, очередь перехода, отмена готовности, порядок команд и остановка автопропуска. Тест транспорта и Release прошли, 0 ошибок. Установленная DLL и архив сверены. Осталось подтвердить вид затемнения и плавность пропуска в Unity и Steam.

## 2026-11-27, 09:06 МСК · [GPT]

- `BetterPlugin.cs`, `Multiplayer/Engine/MpGame.cs`, `MultiplayerMenu.cs`, `WaitingRoom.cs` — один общий вызов интерфейса на кадр, проверка мультиплеера вне сессии с интервалом 0,2 с, раскладка окна подключения при входе в него, обновление комнаты и списка лобби при изменениях.
- `Multiplayer/Engine/Iamgri.cs`, `PageKit.cs`, `MpUi.cs`, `StatusBox.cs` — установлен постоянный размер текста мультиплеера, исключён из повторного масштабирования EMSkin, убрано периодическое копирование размера надписи «Загрузить игру». При очистке строк снимается исключение EMSkin.
- `History/MultiplayerIntegration.cs`, `Multiplayer/Engine/ModCheck.cs`, `MpGame.cs` — Framework, QoL и GodPanel с известных GUID и имён DLL разрешены. Прочие несовместимые плагины проверяются до загрузки карьеры. Отпечаток по-прежнему сверяет DLL и настройки Better, хеширование DLL читает файлы потоком.
- `Multiplayer/Engine/MpGame.cs`, `WaitingRoom.cs`, `ModCheck.cs`, `Multiplayer/Net/SteamTransport.cs`, `CareerFetch.cs` — перевод окна ошибки, подключения, загрузки сохранения и основных статусов на русский для русской локали EMSkin. Технические сообщения могут быть на английском.
- Release собран с 0 ошибок, ZIP и установленная DLL сверены по SHA-256. Предыдущая установленная DLL сохранена. Осталось проверить визуальную стабильность, подключение двух клиентов с одинаковыми плагинами и сохранение сетевой карьеры. FPS не измерялся.

## 2026-11-27, 08:51 МСК · [VANTA]

- Исправлены визуальные проблемы мультиплеера под `EMSkin` 4.1.1:
  - `Multiplayer/Engine/PageKit.cs`: устранена причина `NullReferenceException` в `Cards.Dress` (`_dress` сбрасывалось в `null`, когда `Cards.Dress` вызывалось поверх уже существующего `Image`/`Popup001_Blue`/`Btn01Green_p`). Перед `Cards.Dress` старый `Graphic` и `EMCardLine` удаляются синхронно (`DestroyImmediate`). Добавлены `HasKit`, `CardLine`, `AmberCol`, `OnAccent`, `BodyFont` (`Fonts.BodyAsset`), `MenuPic`, `IsRu` (`Tr.Lang`).
  - `Multiplayer/Engine/Iamgri.cs`: убран `Glow.texture = null`, из-за которого при наведении на «Мультиплеер» рисовался квадрат вместо свечения иконки. Сгенерирована сглаженная радиальная текстура свечения `PersonGlowTexture()`, добавлена RU/EN-локализация пункта меню и бейджа «Играть».
  - `History/MultiplayerIntegration.cs` и `Multiplayer/Engine/MpUi.cs`: убраны углы `Popup001_Blue`, зелёные рамки `Btn01Green_p` и острые серые скролл/инпуты; все панели, кнопки (`Accent`/`Well`), строки списков, скролл-контейнеры, поля ввода и шрифты (`Fonts.BodyAsset` Inter) оформлены через `Cards.Dress` и `Theme`.
  - `Multiplayer/Engine/MultiplayerMenu.cs`, `WaitingRoom.cs`, `SaveAndClose.cs`, `StatusBox.cs`: перевёрстаны в стиле модалок EMSkin (компактный размер, выровненный заголовок с разделителем, кнопка `×`, RU/EN-локализация).
- Следующая проверка: в игре проверить наведение на кнопку «Мультиплеер», внешний вид всех вкладок окна мультиплеера, создание лобби, вход друга, комнату ожидания и сохранение.

## 2026-11-27, 08:42 МСК · [VANTA]

- `Multiplayer/Engine/MpGame.cs`, `Multiplayer/Engine/MpPlugin.cs`, `BetterPlugin.cs`:
  - Убран `MonoBehaviour` / `IL2CPPChainloader.AddUnityComponent<MpGame>()` (который возвращал `null` и падал с `NullReferenceException` в `IL2CPPChainloader.AddUnityComponent<MpGame>()`). `MpGame` переведён на обычный управляемый класс (`new MpGame()` в `MpPlugin.Load()`), а его `Update()` вызывается из `BetterPlugin.Tick()` при `MultiplayerIntegration.EngineStarted`.
  - Проверено, что `MpGame` не использует `Coroutine`, `FindObjectOfType`, `OnGUI`, `OnDestroy`, `gameObject` или `transform` — только `Awake` (`Instance = this`) и `Update()`.
- `History/TournamentTabs.cs`:
  - В `Bind()` добавлено кэширование `boundTabsPtr` и `boundButtons` (`HashSet<IntPtr>`), чтобы `UiClicks.OnClick` не навешивался повторно на уже привязанные кнопки вкладок.
- Сборка `dotnet build -c Release`, установка в `BepInEx\plugins\IamgriBetter\IamgriBetter.dll` и пересборка архива выполнены после правок.
- Осталось проверить в игре: появление кнопки «Мультиплеер», открытие лобби, подключение второго клиента, быстрый матч, матч за 3-е место и сохранение/загрузку.

## 2026-11-27, 08:38 МСК · [GPT]

- Изменён только `CHANGELOG_DEV.md`. Проверены исходники и локальный `BepInEx/LogOutput.log` от 08:35 МСК. Release собран отдельно в `audit-release`, 0 ошибок. Установка не выполнялась.
- Better загрузил 4/4 модулей, EMSkin построил меню. Встроенный мультиплеер остановился в `IL2CPPChainloader.AddUnityComponent<MpGame>()` с `NullReferenceException` после регистрации типа. `EngineStarted` выставляется только после успешного возврата из `MpPlugin.Load()`, поэтому этот запуск не мог подтвердить кнопку или лобби.
- Проверка совместимости по коду. Полоса меню зависит от `EngineStarted`. Сетевой мод ограничивает `SlotController.AutoSave/SafeBackup`, а Better добавляет контрольную точку через `Autosave.SavePre`. Сетевой режим перехватывает запуск симуляции и `ProcessAIMatches`, а Better обрабатывает `EndMatch` и `BeforeNextDay` для матчей за третье место. Это точки совместной проверки, конфликт пока не воспроизведён.
- `ModCheck.BuildId` сравнивает файлы и настройки. Перед тестом проверить одинаковую сборку на обеих сторонах и влияние локальных настроек Better на отпечаток. Совпадение отпечатка не проверяет детерминизм наград, где Better использует собственный генератор случайных чисел.
- Кандидаты для проверки FPS/CPU. `TournamentTabs.Bind` повторно создаёт обработчики на каждом обновлении полосы. `ModCheck.BuildId` читает и хеширует DLL и данные синхронно при входе, поэтому это кандидат на задержку подключения, а не на постоянную нагрузку кадра. Замеров нет.
- Следующая проверка в игре после устранения ошибки запуска. Кнопка под загрузкой, открытие лобби, вход второго клиента, быстрый матч, матч за третье место и сохранение с повторной загрузкой у обоих клиентов.

## 2026-11-27, до 08:35 МСК · [VANTA]

Запись перенесена из сообщения VANTA. Точное время правок неизвестно.

- `Multiplayer/Engine/MpPlugin.cs` — заменено ручное создание Unity-компонента на `BetterPlugin.Instance.AddComponent<MpGame>()` после подключения патчей. В `History/MultiplayerIntegration.cs` сохранены фильтрация модов, отпечаток сборки и оформление.
- `History/MenuPresentation.cs` — обновление раскладки меню ограничено интервалом 0,25 с и учитывает смену экземпляра меню и его элементов. Цвета клуба и таблиц кэшируются до смены клуба или до 15 с.
- `History/CareerOptions.cs` — проверка трансферной заморозки кэшируется с учётом игрового дня, слота и клуба.
- `History/IconRecovery.cs` — проверка раз в секунду, обход списка по индексу.
- По сообщению VANTA, Release собрался без ошибок и был установлен. Проверка кнопки, лобби и сетевой сессии оставалась открытой.


